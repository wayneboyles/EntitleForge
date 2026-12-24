using EntitleForge.Checks;
using EntitleForge.Hosting.Checks;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Fakes;

/// <summary>
/// The license server's check endpoint, without a network: answers with a signed verdict the test chooses.
/// </summary>
/// <param name="vendor">Signs the answers.</param>
/// <param name="time">The server's clock.</param>
internal sealed class FakeLicenseServer(TestVendor vendor, FakeTime time) : ILicenseCheckClient
{
    private int _calls;

    /// <summary>
    /// The verdict in every answer.
    /// </summary>
    public LicenseCheckVerdict Verdict { get; set; } = LicenseCheckVerdict.Valid;

    /// <summary>
    /// False makes every call fail, as when the network is down.
    /// </summary>
    public bool IsReachable { get; set; } = true;

    /// <summary>
    /// When set, replaces the real answer, to act out a fake or broken server.
    /// </summary>
    public Func<LicenseCheckRequest, SignedLicenseCheck?>? Answer { get; set; }

    /// <summary>
    /// How often the server was asked.
    /// </summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>
    /// The last request.
    /// </summary>
    public LicenseCheckRequest? LastRequest { get; private set; }

    /// <summary>
    /// Answers a check.
    /// </summary>
    /// <param name="serverUrl">Ignored.</param>
    /// <param name="request">The request.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The signed answer.</returns>
    public Task<SignedLicenseCheck?> CheckAsync(Uri serverUrl, LicenseCheckRequest request, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        LastRequest = request;
        ct.ThrowIfCancellationRequested();
        if (!IsReachable)
        {
            throw new HttpRequestException("No route to host");
        }

        return Task.FromResult(Answer is null ? Sign(request) : Answer(request));
    }

    /// <summary>
    /// Creates the genuine answer to a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The signed answer.</returns>
    public SignedLicenseCheck Sign(LicenseCheckRequest request) =>
        LicenseCheckSigning.Sign(
            new LicenseCheckAnswer(request.ProductId, request.LicenseId, Verdict, request.Nonce, time.Now, request.MachineId),
            TestVendor.KeyId, vendor.SigningKey);
}
