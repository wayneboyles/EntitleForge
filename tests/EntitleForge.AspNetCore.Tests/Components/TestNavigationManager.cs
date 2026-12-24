using Microsoft.AspNetCore.Components;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Holds the address a router test starts at.
/// </summary>
internal sealed class TestNavigationManager : NavigationManager
{
    private const string Root = "http://localhost/";

    /// <summary>
    /// Opens an address.
    /// </summary>
    /// <param name="path">The path, without a leading slash.</param>
    public TestNavigationManager(string path) => Initialize(Root, Root + path);
}
