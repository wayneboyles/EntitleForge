using System.Collections.Frozen;
using EntitleForge.Checks;
using EntitleForge.Hosting.Checks;
using EntitleForge.Hosting.Storage;
using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Products;
using EntitleForge.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EntitleForge.Hosting;

/// <summary>
/// Holds the current license state for the whole process. Registered as a singleton: one license per installation.
/// </summary>
/// <remarks>
/// Reading state is lock-free: <see cref="Current"/> is an immutable snapshot that is swapped in whole.
/// <see cref="Changed"/> fires after every state change. Blazor components should marshal back with InvokeAsync.
/// </remarks>
public sealed class LicenseService
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How many earlier licenses the store remembers (see <see cref="StoredLicense.Removed"/>).
    /// </summary>
    private const int RememberedLicenses = 32;

    private readonly ILicenseStore _store;
    private readonly LicenseValidator _validator;
    private readonly TimeProvider _time;
    private readonly LicensingOptions _options;
    private readonly ILogger<LicenseService> _logger;
    private readonly ILicenseCheckClient? _checkClient;
    private readonly FrozenDictionary<byte, byte[]> _trustedKeys;
    private readonly Lock _gate = new();
    private volatile LicenseValidationResult _current = new(LicenseStatus.NotActivated, null);
    private volatile StoredLicense? _stored;

    /// <summary>
    /// True while <see cref="_stored"/> holds something the store doesn't, because saving failed. Guarded by <see cref="_gate"/>.
    /// </summary>
    private bool _hasUnsavedState;

    /// <summary>
    /// Creates the service and loads the stored license.
    /// </summary>
    /// <param name="product">The product this app is.</param>
    /// <param name="store">Where the license is kept between runs.</param>
    /// <param name="validator">Checks keys; must be for <paramref name="product"/>.</param>
    /// <param name="time">The clock.</param>
    /// <param name="options">Licensing settings.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="checkClient">Talks to the license server. Required when the product has <see cref="LicensedProduct.OnlineCheck"/>.</param>
    /// <exception cref="InvalidOperationException">The validator is for another product, or online checks are on without a check client.</exception>
    public LicenseService(LicensedProduct product, ILicenseStore store, LicenseValidator validator, TimeProvider time,
        IOptions<LicensingOptions> options, ILogger<LicenseService> logger, ILicenseCheckClient? checkClient = null)
    {
        Product = product;
        _store = store;
        _validator = validator;
        _time = time;
        _options = options.Value;
        _logger = logger;
        _checkClient = checkClient;
        _trustedKeys = product.TrustedKeys.ToFrozenDictionary(k => k.Key, k => k.Value.ToArray());
        if (validator.ProductId != product.ProductId)
        {
            throw new InvalidOperationException($"The validator is for product {validator.ProductId}, not {product.Name} ({product.ProductId}).");
        }

        if (product.OnlineCheck is { } check)
        {
            if (checkClient is null)
            {
                throw new InvalidOperationException($"{product.Name} checks licenses online, but no {nameof(ILicenseCheckClient)} was given.");
            }

            if (check.ServerUrl.Scheme != Uri.UriSchemeHttps && !check.ServerUrl.IsLoopback)
            {
                _logger.LogWarning("The license server {Server} is not HTTPS. Answers are signed, so they can't be faked, but anyone on the network can see license and machine ids, or block checks.", check.ServerUrl);
            }
        }

        Machine = MachineIdProvider.GetCurrent(product.Code);
        if (!Machine.IsStable)
        {
            _logger.LogWarning("No stable machine id was found (using {Source}). Machine-bound licenses may stop working if the host changes.", Machine.Source);
        }

        Refresh();
    }

    /// <summary>
    /// Raised after the license state changes: a key activated or removed, an expiry, or a server verdict.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// The product this app is, with its edition and feature names.
    /// </summary>
    public LicensedProduct Product { get; }

    /// <summary>
    /// This installation's machine id. The customer sends it to you to get a machine-bound key.
    /// </summary>
    public MachineIdResult Machine { get; }

    /// <summary>
    /// The current license state.
    /// </summary>
    public LicenseValidationResult Current => _current;

    /// <summary>
    /// True when a valid license is active.
    /// </summary>
    public bool IsLicensed => _current.IsValid;

    /// <summary>
    /// When the active key was activated on this installation, or null when there is none.
    /// </summary>
    public DateTimeOffset? ActivatedUtc => _stored is { HasKey: true } s ? s.ActivatedUtc : null;

    /// <summary>
    /// Where the license is stored, for display.
    /// </summary>
    public string StorageLocation => _store.Location;

    /// <summary>
    /// How the stored license is protected, for display.
    /// </summary>
    public string StorageProtection => _store.Protection;

    /// <summary>
    /// True when the license is confirmed with the license server: the product has online checks on and the active license
    /// isn't an offline-only one (<see cref="LicenseFlags.OfflineOnly"/>).
    /// </summary>
    public bool ChecksOnline => Product.OnlineCheck is not null && _current.License?.IsOfflineOnly != true;

    /// <summary>
    /// When the license server last confirmed the license (or the grace period started). Online checks only.
    /// </summary>
    public DateTimeOffset? LastConfirmedUtc => ChecksOnline && _stored is { HasKey: true } s ? s.ConfirmedUtc : null;

    /// <summary>
    /// When the license stops working if the server can't be reached before then. Online checks only.
    /// </summary>
    public DateTimeOffset? ConfirmBeforeUtc => LastConfirmedUtc + Product.OnlineCheck?.GracePeriod;

    /// <summary>
    /// Why the last online check failed, or null when it succeeded (or none was made in this process).
    /// </summary>
    public string? LastCheckError { get; private set; }

    /// <summary>
    /// When this process last tried to reach the license server, or null when it hasn't.
    /// </summary>
    public DateTimeOffset? LastCheckAttemptUtc { get; private set; }

    /// <summary>
    /// Checks whether the active license includes every flag in <paramref name="feature"/>. No flags (Feature.None) is always enabled.
    /// </summary>
    /// <param name="feature">The feature bits.</param>
    /// <returns>True when the features may be used.</returns>
    public bool IsEnabled(ulong feature) =>
        feature == 0 || (_current is { IsValid: true, License: { } l } && l.HasAllFeatures(feature));

    /// <summary>
    /// Checks whether the active license includes every flag in <paramref name="feature"/>. No flags (Feature.None) is always enabled.
    /// </summary>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="feature">The feature, or several combined.</param>
    /// <returns>True when the features may be used.</returns>
    public bool IsEnabled<TFeature>(TFeature feature) where TFeature : struct, Enum => IsEnabled(FeatureMask.Of(feature));

    /// <summary>
    /// Checks whether the active license includes at least one flag in <paramref name="feature"/>.
    /// </summary>
    /// <param name="feature">The feature bits.</param>
    /// <returns>True when any of the features may be used.</returns>
    public bool IsAnyEnabled(ulong feature) =>
        feature == 0 || (_current is { IsValid: true, License: { } l } && l.HasAnyFeature(feature));

    /// <summary>
    /// Throws unless the feature is licensed. Use in services and endpoints, so features are enforced on the server as well as in the UI.
    /// </summary>
    /// <param name="feature">The feature bits.</param>
    /// <exception cref="FeatureNotLicensedException">The feature is not licensed.</exception>
    public void EnsureEnabled(ulong feature)
    {
        if (!IsEnabled(feature))
        {
            throw new FeatureNotLicensedException(feature, Product.Describe(feature));
        }
    }

    /// <summary>
    /// Throws unless the feature is licensed. Use in services and endpoints, so features are enforced on the server as well as in the UI.
    /// </summary>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="feature">The feature, or several combined.</param>
    /// <exception cref="FeatureNotLicensedException">The feature is not licensed.</exception>
    public void EnsureEnabled<TFeature>(TFeature feature) where TFeature : struct, Enum => EnsureEnabled(FeatureMask.Of(feature));

    /// <summary>
    /// Gets the value of a limit for the active license's edition, such as how many checks the customer may create.
    /// The app counts what is in use and compares it with this.
    /// </summary>
    /// <typeparam name="TLimit">The product's Limit enum.</typeparam>
    /// <param name="limit">The limit.</param>
    /// <returns>The value; <see cref="LicensedLimit.Unlimited"/> for no limit; 0 without a valid license.</returns>
    /// <exception cref="ArgumentException">The product has no such limit.</exception>
    public long GetLimit<TLimit>(TLimit limit) where TLimit : struct, Enum
    {
        // Looked up first, so a wrong limit is noticed without a license too.
        var license = _current is { IsValid: true, License: { } l } ? l : null;
        var value = Product.GetLimit(limit, license?.Edition ?? 0);
        return license is null ? 0 : value;
    }

    /// <summary>
    /// Checks a key. If it is valid, saves it and makes it the active license. Otherwise nothing changes.
    /// When the product checks licenses online, the key is first confirmed with the server: a revoked or replaced
    /// key is refused. If the server can't be reached the key is accepted and the grace period starts (or, for a key
    /// this installation had before, carries on from where it was).
    /// </summary>
    /// <param name="key">The key text the user entered.</param>
    /// <param name="ct">Cancels the server check.</param>
    /// <returns>The result; when it is valid, the key is now the active license.</returns>
    public async Task<LicenseValidationResult> ActivateAsync(string key, CancellationToken ct = default)
    {
        var result = _validator.Validate(key, Machine.Id, _time.GetUtcNow());
        if (!result.IsValid)
        {
            _logger.LogWarning("License activation rejected: {Status}", result.Status);
            return result;
        }

        LicenseCheckAnswer? answer = null;
        if (Product.OnlineCheck is { } check && !result.License!.IsOfflineOnly)
        {
            answer = await QueryServerAsync(check, result.License!, ct);
            if (answer is { Verdict: not LicenseCheckVerdict.Valid })
            {
                _logger.LogWarning("License activation rejected by the license server: {Verdict}", answer.Verdict);
                return new(StatusFor(answer.Verdict), result.License);
            }
        }

        return Install(key, result.License!, answer);
    }

    /// <summary>
    /// Synchronous activation without contacting the license server. With online checks on, the key is confirmed at
    /// the next background check instead. Prefer <see cref="ActivateAsync"/>.
    /// </summary>
    /// <param name="key">The key text the user entered.</param>
    /// <returns>The result; when it is valid, the key is now the active license.</returns>
    public LicenseValidationResult Activate(string key)
    {
        var result = _validator.Validate(key, Machine.Id, _time.GetUtcNow());
        if (!result.IsValid)
        {
            _logger.LogWarning("License activation rejected: {Status}", result.Status);
            return result;
        }
        return Install(key, result.License!, answer: null);
    }

    /// <summary>
    /// Removes the license. The store keeps the clock check and, with online checks, what the server said about the license,
    /// so entering the same key again carries on from there.
    /// </summary>
    public void Deactivate()
    {
        lock (_gate)
        {
            var prior = _stored;
            if (prior is not null)
            {
                var now = _time.GetUtcNow();
                var removed = new StoredLicense(null, prior.ActivatedUtc, Max(prior.LastSeenUtc, now), Removed: Remember(prior, except: null));
                _store.Save(removed);
                _stored = removed;
                _hasUnsavedState = false;
            }
            _current = new(LicenseStatus.NotActivated, null);
        }
        _logger.LogInformation("License removed");
        RaiseChanged();
    }

    /// <summary>
    /// Reloads and re-checks the stored license. Runs at startup and on a timer.
    /// </summary>
    public void Refresh()
    {
        LicenseValidationResult before, after;
        lock (_gate)
        {
            before = _current;
            var now = _time.GetUtcNow();
            var stored = LoadStored();

            if (stored is { HasKey: true, ConfirmedUtc: null } && Product.OnlineCheck is not null)
            {
                // Online checks were turned on after this license was activated: the grace period starts now.
                stored = stored with { ConfirmedUtc = now };
                TrySave(stored);
            }

            after = Evaluate(stored, now);
            // Also once expired: otherwise setting the clock back to before the expiry date would revive the license.
            if (after.Status is LicenseStatus.Valid or LicenseStatus.CheckOverdue or LicenseStatus.Expired && stored is not null
                && now - stored.LastSeenUtc > TimeSpan.FromHours(1))
            {
                // Save the newest time seen, at most once an hour so the disk is not written constantly.
                stored = stored with { LastSeenUtc = now };
                TrySave(stored);
            }

            _stored = stored;
            _current = after;
        }

        RaiseIfChanged(before, after);
    }

    /// <summary>
    /// Checks whether an online check should be made now: checks are on, a license is active, and the interval has passed or
    /// the clock looks set back (the server's time can settle that).
    /// </summary>
    /// <returns>True when a check is due.</returns>
    public bool IsCheckDue()
    {
        if (Product.OnlineCheck is not { } check || _stored is not { HasKey: true } stored || _current.License is not { IsOfflineOnly: false })
        {
            return false;
        }

        var now = _time.GetUtcNow();
        return stored.ConfirmedUtc is not { } confirmed || now - confirmed >= check.Interval || now < confirmed || stored.Verdict is not null
               || _current.Status == LicenseStatus.ClockTampered;
    }

    /// <summary>
    /// Confirms the active license with the license server. A revoked or replaced license stops working at once, and stays
    /// stopped across restarts. Runs in the background (<see cref="LicenseMonitor"/>); call it for a "Check now" button.
    /// </summary>
    /// <param name="ct">Cancels the check.</param>
    /// <returns>What happened.</returns>
    public async Task<LicenseCheckOutcome> CheckOnlineAsync(CancellationToken ct = default)
    {
        if (Product.OnlineCheck is not { } check)
        {
            return LicenseCheckOutcome.NotNeeded;
        }

        var stored = _stored;
        if (stored is not { HasKey: true })
        {
            return LicenseCheckOutcome.NotNeeded;
        }

        var decoded = _validator.Validate(stored.Key, Machine.Id, _time.GetUtcNow());
        if (decoded.License is null || decoded.Status is not LicenseStatus.Valid || decoded.License.IsOfflineOnly)
        {
            return LicenseCheckOutcome.NotNeeded;
        }

        var answer = await QueryServerAsync(check, decoded.License, ct);

        LicenseValidationResult before, after;
        lock (_gate)
        {
            before = _current;
            var now = _time.GetUtcNow();
            if (answer is not null && _stored is { } current && current.Key == stored.Key)
            {
                // The server's signed time replaces the clock floor: a clock set back is noticed (for licenses where that
                // matters), and one that was wrongly ahead before is forgiven once the server vouches for the time.
                var updated = answer.Verdict == LicenseCheckVerdict.Valid
                    ? current with { ConfirmedUtc = now, Verdict = null, LastSeenUtc = answer.ServerTimeUtc }
                    : current with { Verdict = answer.Verdict, LastSeenUtc = answer.ServerTimeUtc };
                TrySave(updated);
                _stored = updated;
            }
            after = _current = Evaluate(_stored, now);
        }
        RaiseIfChanged(before, after);

        return answer?.Verdict switch
        {
            null => LicenseCheckOutcome.Failed,
            LicenseCheckVerdict.Valid => LicenseCheckOutcome.Confirmed,
            _ => LicenseCheckOutcome.Rejected,
        };
    }

    /// <summary>
    /// Makes a verified key the active license, unless what this installation already knows says otherwise
    /// (the clock was set back, or the server rejected this license earlier). Then nothing changes.
    /// </summary>
    private LicenseValidationResult Install(string key, LicenseData license, LicenseCheckAnswer? answer)
    {
        LicenseValidationResult result;
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var prior = _stored;
            var removed = Remember(prior, except: license.LicenseId);

            // What this installation already knows about this license: the active one again, or one removed earlier.
            DateTimeOffset? confirmed = null;
            LicenseCheckVerdict? verdict = null;
            var activated = now;
            if (prior is { HasKey: true } && IdOf(prior.Key) == license.LicenseId)
            {
                (confirmed, verdict, activated) = (prior.ConfirmedUtc, prior.Verdict, prior.ActivatedUtc);
            }
            else if (prior?.Removed?.FirstOrDefault(r => r.LicenseId == license.LicenseId) is { } before)
            {
                (confirmed, verdict) = (before.ConfirmedUtc, before.Verdict);
            }

            // A clock that was ahead by mistake leaves a time in the future behind. A key that is new here and was issued later
            // than the active one is the way out: its signed issue date, which Evaluate checks, is then the earliest time allowed.
            var lastSeen = IsNewerKey(prior, license) ? now : Max(prior?.LastSeenUtc, now);
            if (answer is not null)
            {
                (confirmed, verdict, lastSeen) = (now, null, answer.ServerTimeUtc);
            }
            else if (Product.OnlineCheck is not null)
            {
                confirmed ??= now; // never confirmed here: the grace period starts now
            }
            else
            {
                (confirmed, verdict) = (null, null);
            }

            var candidate = new StoredLicense(LicenseKeyCodec.Normalize(key), activated, lastSeen, confirmed, verdict, removed);
            result = Evaluate(candidate, now);
            if (!result.IsValid)
            {
                _logger.LogWarning("License activation rejected: {Status} (from this installation's earlier state)", result.Status);
                return result;
            }

            _store.Save(candidate);
            _stored = candidate;
            _hasUnsavedState = false;
            _current = result;
        }

        _logger.LogInformation("License {LicenseId} activated for {Customer}", license.LicenseId, license.CustomerName);
        RaiseChanged();
        return result;
    }

    /// <summary>
    /// Validates the key, then applies the clock check and, with online checks, the server's last verdict and the grace period.
    /// </summary>
    private LicenseValidationResult Evaluate(StoredLicense? stored, DateTimeOffset now)
    {
        var result = _validator.Validate(stored?.Key, Machine.Id, now);
        if (!result.IsValid || stored is null)
        {
            return result;
        }

        var license = result.License!;
        var checkedOnline = Product.OnlineCheck is not null && !license.IsOfflineOnly;

        // The clock matters for licenses that expire, and for the grace period of online checks. It can't be earlier than
        // the latest time this installation has seen, or than the key's own issue date.
        if (license.ExpiresUtc is not null || checkedOnline)
        {
            var floor = Max(stored.LastSeenUtc, license.IssuedUtc);
            if (now < floor - _options.ClockSkewTolerance)
            {
                return result with { Status = LicenseStatus.ClockTampered };
            }
        }

        // An offline-only license is never checked online, so neither a verdict nor the grace period applies to it.
        if (checkedOnline)
        {
            if (stored.Verdict is { } v and not LicenseCheckVerdict.Valid)
            {
                return result with { Status = StatusFor(v) };
            }

            // A confirmation in the future was made while the clock was ahead. It would keep the grace period from ever
            // running out, so it doesn't count: the server has to confirm the license again.
            if (stored.ConfirmedUtc is { } confirmed
                && (now - confirmed > Product.OnlineCheck!.GracePeriod || confirmed - now > _options.ClockSkewTolerance))
            {
                return result with { Status = LicenseStatus.CheckOverdue };
            }
        }
        return result;
    }

    private static LicenseStatus StatusFor(LicenseCheckVerdict verdict) =>
        verdict == LicenseCheckVerdict.Replaced ? LicenseStatus.Replaced : LicenseStatus.Revoked;

    /// <summary>
    /// Asks the server about <paramref name="license"/>. Returns null when there is no trustworthy answer.
    /// </summary>
    private async Task<LicenseCheckAnswer?> QueryServerAsync(OnlineLicenseCheck check, LicenseData license, CancellationToken ct)
    {
        var request = new LicenseCheckRequest(Product.ProductId, license.LicenseId, Machine.Id.ToString(), LicenseCheckSigning.NewNonce());
        LastCheckAttemptUtc = _time.GetUtcNow();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(CheckTimeout);
            var response = await _checkClient!.CheckAsync(check.ServerUrl, request, timeout.Token);
            var answer = LicenseCheckSigning.Verify(response, request, _trustedKeys);
            if (answer is null)
            {
                LastCheckError = "The license server's answer could not be verified.";
                _logger.LogWarning("License check: the answer from {Server} was not signed by a trusted key or did not match the request", check.ServerUrl);
                return null;
            }

            LastCheckError = null;
            _logger.LogInformation("License check for {LicenseId}: {Verdict}", license.LicenseId, answer.Verdict);
            return answer;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // the caller gave up (shutdown): not a failed check
        }
        catch (Exception ex)
        {
            // Whatever went wrong (network, timeout, a garbled or hostile response, a custom client's own error), there is
            // no trustworthy answer: the grace period applies. Never let it escape into activation or the background loop.
            LastCheckError = ex is OperationCanceledException ? "The license server did not answer in time." : $"The license server could not be reached ({ex.Message}).";
            _logger.LogWarning("License check against {Server} failed: {Error}", check.ServerUrl, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// The earlier licenses to keep: those already remembered, plus <paramref name="prior"/>'s active one; newest first.
    /// </summary>
    private static List<RemovedLicense> Remember(StoredLicense? prior, Guid? except)
    {
        var list = new List<RemovedLicense>();
        if (prior is { HasKey: true } && IdOf(prior.Key) is { } id && id != except)
        {
            list.Add(new(id, prior.ConfirmedUtc, prior.Verdict));
        }

        foreach (var r in prior?.Removed ?? [])
        {
            if (r.LicenseId != except && list.TrueForAll(x => x.LicenseId != r.LicenseId))
            {
                list.Add(r);
            }
        }

        return list.Count > RememberedLicenses ? list[..RememberedLicenses] : list;
    }

    /// <summary>
    /// Checks whether a license was issued later than the active one and was never active here before. An earlier license must
    /// not qualify, or switching between two keys would reset the clock check.
    /// </summary>
    private static bool IsNewerKey(StoredLicense? prior, LicenseData license) =>
        prior is { HasKey: true } && LicenseKeyCodec.TryDecode(prior.Key, out var active)
        && license.IssuedUtc > active!.License.IssuedUtc
        && prior.Removed?.Any(r => r.LicenseId == license.LicenseId) is not true;

    private static Guid? IdOf(string? key) => LicenseKeyCodec.TryDecode(key, out var d) ? d!.License.LicenseId : null;

    private static DateTimeOffset Max(DateTimeOffset? a, DateTimeOffset b) => a is { } x && x > b ? x : b;

    private void RaiseIfChanged(LicenseValidationResult before, LicenseValidationResult after)
    {
        if (before.Status != after.Status || before.License?.LicenseId != after.License?.LicenseId)
        {
            _logger.LogInformation("License status: {Status}", after.Status);
            RaiseChanged();
        }
    }

    /// <summary>
    /// Calls every subscriber, so one that throws can't stop the others or fail the activation that triggered it.
    /// </summary>
    private void RaiseChanged()
    {
        if (Changed is not { } handlers)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList().Cast<Action>())
        {
            try { handler(); }
            catch (Exception ex) { _logger.LogError(ex, "A LicenseService.Changed handler failed"); }
        }
    }

    /// <summary>
    /// Reads the store. After a failed save the state in memory is newer (it may hold a revocation), so that is kept and
    /// saved again, unless another instance of the app has stored a different key since.
    /// </summary>
    private StoredLicense? LoadStored()
    {
        var loaded = _store.Load();
        if (!_hasUnsavedState || _stored is not { } unsaved)
        {
            return loaded;
        }

        if (loaded is not null && loaded.Key != unsaved.Key)
        {
            _hasUnsavedState = false;
            return loaded;
        }

        TrySave(unsaved);
        return unsaved;
    }

    /// <summary>
    /// Saves state that must not be lost when saving fails. The caller makes <paramref name="stored"/> the current state.
    /// </summary>
    private void TrySave(StoredLicense stored)
    {
        try
        {
            _store.Save(stored);
            _hasUnsavedState = false;
        }
        catch (Exception ex)
        {
            _hasUnsavedState = true;
            _logger.LogWarning(ex, "Could not update the license store. The change is kept in memory and saved again at the next refresh");
        }
    }
}
