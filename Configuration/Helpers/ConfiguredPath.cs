namespace VecTool.Configuration.Helpers;

/// <summary>
/// Resolves a path read from configuration: trims it and expands environment variables
/// such as <c>%APPDATA%</c>.
/// </summary>
public static class ConfiguredPath
{
    /// <summary>Returns the expanded path, or null when <paramref name="raw"/> is null or whitespace.</summary>
    public static string? Resolve(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return Environment.ExpandEnvironmentVariables(raw.Trim());
    }
}
