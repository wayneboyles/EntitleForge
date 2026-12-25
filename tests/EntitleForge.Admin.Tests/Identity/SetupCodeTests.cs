using System.Security.AccessControl;
using System.Security.Principal;

using EntitleForge.Admin.Identity;

using Microsoft.Extensions.Logging.Abstractions;

namespace EntitleForge.Admin.Tests.Identity;

/// <summary>
/// Tests for <see cref="SetupCode"/>, which protects first-run setup.
/// </summary>
public sealed class SetupCodeTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("entitleforge-tests-").FullName;
    private readonly SetupCode _setup;

    /// <summary>
    /// Uses an empty data folder.
    /// </summary>
    public SetupCodeTests() => _setup = new SetupCode(_folder, NullLogger<SetupCode>.Instance);

    /// <summary>
    /// Deletes the folder.
    /// </summary>
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// The file holds the code, which may be typed in lower case and without dashes.
    /// </summary>
    [Fact]
    public void The_code_in_the_file_is_accepted()
    {
        _setup.Create();

        var code = ReadCode();
        Assert.Equal(Path.Combine(_folder, "entitleforge-setup.txt"), _setup.Location);
        Assert.Matches("^[A-Z2-7]{4}(-[A-Z2-7]{4}){3}$", code);
        Assert.True(_setup.Matches(code));
        Assert.True(_setup.Matches($" {code.Replace("-", "").ToLowerInvariant()} "));
    }

    /// <summary>
    /// Anything else is refused.
    /// </summary>
    /// <param name="typed">What was typed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAA")]
    [InlineData("AAAA-AAAA-AAAA-AAAA")]
    public void A_wrong_code_is_refused(string? typed)
    {
        Assert.False(_setup.Matches(typed)); // no code yet

        _setup.Create();

        Assert.False(_setup.Matches(typed));
    }

    /// <summary>
    /// A new start replaces the code, and also a file that someone else put there.
    /// </summary>
    [Fact]
    public void A_new_code_replaces_the_earlier_one()
    {
        _setup.Create();
        var first = ReadCode();
        File.WriteAllText(_setup.Location, "AAAA-AAAA-AAAA-AAAA");

        _setup.Create();

        Assert.False(_setup.Matches(first));
        Assert.False(_setup.Matches("AAAA-AAAA-AAAA-AAAA"));
        Assert.True(_setup.Matches(ReadCode()));
    }

    /// <summary>
    /// After use the file is gone and the code no longer works.
    /// </summary>
    [Fact]
    public void A_used_code_is_deleted()
    {
        _setup.Create();
        var code = ReadCode();

        _setup.Delete();

        Assert.False(File.Exists(_setup.Location));
        Assert.False(_setup.Matches(code));
    }

    /// <summary>
    /// Other accounts can't read the file, whatever the folder allows.
    /// </summary>
    [Fact]
    public void Only_administrators_and_this_account_can_read_the_file()
    {
        _setup.Create();

        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_setup.Location));
            return;
        }

        var allowed = new[]
        {
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            WindowsIdentity.GetCurrent().User!,
        };
        var security = new FileInfo(_setup.Location).GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            Assert.Contains((SecurityIdentifier)rule.IdentityReference, allowed);
        }
    }

    private string ReadCode() => File.ReadAllText(_setup.Location).Trim();
}
