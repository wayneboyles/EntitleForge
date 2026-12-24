using System.Text;
using EntitleForge.Checks;
using EntitleForge.Hosting;
using EntitleForge.Hosting.Storage;
using EntitleForge.Machines;
using EntitleForge.Testing;
using EntitleForge.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EntitleForge.Tests.Hosting.Storage;

/// <summary>
/// Tests for <see cref="LicenseFileStore"/>, on real files in a temporary folder.
/// </summary>
public sealed class LicenseFileStoreTests : IDisposable
{
    private static readonly StoredLicense License = new("AAAAA-BBBBB", FakeTime.Start, FakeTime.Start.AddDays(1));

    private readonly TestVendor _vendor = new();
    private readonly TemporaryFolder _folder = new();

    /// <summary>
    /// Deletes the folder and disposes the signing key.
    /// </summary>
    public void Dispose()
    {
        _folder.Dispose();
        _vendor.Dispose();
    }

    /// <summary>
    /// Everything that is saved is loaded again.
    /// </summary>
    [Fact]
    public void A_saved_license_can_be_loaded()
    {
        var store = CreateStore();
        Assert.Null(store.Load());
        var removed = new RemovedLicense(Guid.NewGuid(), FakeTime.Start, LicenseCheckVerdict.Revoked);

        store.Save(License with { ConfirmedUtc = FakeTime.Start, Verdict = LicenseCheckVerdict.Replaced, Removed = [removed] });
        var loaded = CreateStore().Load();

        Assert.NotNull(loaded);
        Assert.Equal([removed], loaded.Removed);
        Assert.Equal(License with { ConfirmedUtc = FakeTime.Start, Verdict = LicenseCheckVerdict.Replaced }, loaded with { Removed = null });
    }

    /// <summary>
    /// Saving again replaces the file, also when a crash left a temporary file behind.
    /// </summary>
    [Fact]
    public void Saving_again_replaces_the_file()
    {
        var store = CreateStore();
        store.Save(License);
        File.WriteAllText(store.Location + ".tmp", "left behind by a crash");

        store.Save(License with { Key = "CCCCC" });

        Assert.Equal("CCCCC", store.Load()!.Key);
        Assert.Equal([store.Location], Directory.GetFiles(_folder.Path));
    }

    /// <summary>
    /// Deleting removes the file, and is harmless when there is none.
    /// </summary>
    [Fact]
    public void Delete_removes_the_file()
    {
        var store = CreateStore();
        store.Save(License);

        store.Delete();
        store.Delete();

        Assert.False(File.Exists(store.Location));
        Assert.Null(store.Load());
    }

    /// <summary>
    /// A damaged file counts as no license, so the app still starts.
    /// </summary>
    [Fact]
    public void A_damaged_file_counts_as_no_license()
    {
        var store = CreateStore();
        store.Save(License);

        File.WriteAllText(store.Location, "garbage");

        Assert.Null(store.Load());
    }

    /// <summary>
    /// A file copied to another machine counts as no license, and doesn't show the key.
    /// </summary>
    [Fact]
    public void A_file_copied_to_another_machine_counts_as_no_license()
    {
        var here = CreateStore(new MachineBoundAesSealer(MachineId.FromRaw("here", "acme"), "acme"));
        var elsewhere = CreateStore(new MachineBoundAesSealer(MachineId.FromRaw("elsewhere", "acme"), "acme"));

        here.Save(License);

        Assert.NotNull(here.Load());
        Assert.Null(elsewhere.Load());
        Assert.DoesNotContain("AAAAA", Encoding.Latin1.GetString(File.ReadAllBytes(here.Location)));
    }

    /// <summary>
    /// Files written by earlier versions, which had fewer fields, are still read. The names must not change.
    /// </summary>
    [Fact]
    public void Files_from_earlier_versions_are_still_read()
    {
        var store = CreateStore();
        Directory.CreateDirectory(_folder.Path);

        File.WriteAllText(store.Location, """{"Key":"AAAAA-BBBBB","ActivatedUtc":"2026-06-01T12:00:00+00:00","LastSeenUtc":"2026-06-02T12:00:00+00:00"}""");
        Assert.Equal(License, store.Load());

        File.WriteAllText(store.Location, """
            {"Key":null,"ActivatedUtc":"2026-06-01T12:00:00+00:00","LastSeenUtc":"2026-06-02T12:00:00+00:00","ConfirmedUtc":"2026-06-01T12:00:00+00:00","Verdict":"Revoked",
             "Removed":[{"LicenseId":"00112233-4455-6677-8899-aabbccddeeff","ConfirmedUtc":null,"Verdict":"Replaced"}]}
            """);
        var loaded = store.Load()!;
        Assert.False(loaded.HasKey);
        Assert.Equal(FakeTime.Start, loaded.ConfirmedUtc);
        Assert.Equal(LicenseCheckVerdict.Revoked, loaded.Verdict);
        Assert.Equal([new RemovedLicense(Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), null, LicenseCheckVerdict.Replaced)], loaded.Removed);
    }

    /// <summary>
    /// Linux: only the service account can open the folder and the file.
    /// </summary>
    [Fact]
    public void On_linux_only_the_owner_has_access()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix file modes don't exist on Windows.");
            return;
        }

        var store = CreateStore();
        store.Save(License);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(store.Location));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_folder.Path));
    }

    /// <summary>
    /// Windows: the folder and the file don't inherit permissions, so other local users can't read them.
    /// </summary>
    [Fact]
    public void On_windows_permissions_are_not_inherited()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Access control lists only exist on Windows.");
            return;
        }

        var store = CreateStore();
        store.Save(License);

        Assert.True(new FileInfo(store.Location).GetAccessControl().AreAccessRulesProtected);
        Assert.True(new DirectoryInfo(_folder.Path).GetAccessControl().AreAccessRulesProtected);
    }

    /// <summary>
    /// The configured folder is used when there is one. Otherwise the folder is named after the product.
    /// </summary>
    [Fact]
    public void ResolveDirectory_prefers_the_configured_folder()
    {
        Assert.Equal(_folder.Path, LicenseFileStore.ResolveDirectory(_folder.Path, "acme"));

        if (OperatingSystem.IsWindows())
        {
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            Assert.Equal(Path.Combine(programData, "acme"), LicenseFileStore.ResolveDirectory(" ", "acme"));
        }
    }

    private LicenseFileStore CreateStore(IDataSealer? sealer = null) =>
        new(sealer ?? new PlainSealer(), _vendor.CreateProduct(), Options.Create(new LicensingOptions { StoragePath = _folder.Path }), NullLogger<LicenseFileStore>.Instance);
}
