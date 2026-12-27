using System.Reflection;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// The version of this app, from <c>src/common.props</c>.
/// </summary>
public static class AppVersion
{
    /// <summary>
    /// Gets the version, such as <c>1.2.3</c>. The build adds "+" and the commit, which are left out.
    /// </summary>
    public static string Current { get; } = typeof(AppVersion).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
