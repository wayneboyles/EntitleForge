namespace EntitleForge.Admin.Utils;

internal static class PathUtils
{
    public static string GetDataPath(IConfiguration configuration)
    {
        var dataDir = configuration["Admin:DataPath"] is { Length: > 0 } configured
            ? Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured))
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EntitleForgeAdmin");

        Directory.CreateDirectory(dataDir);

        return dataDir;
    }
}