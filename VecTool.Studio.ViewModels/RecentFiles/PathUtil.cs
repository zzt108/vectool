namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Path comparison shared by project resolution, root lookup and duplicate checks.</summary>
public static class PathUtil
{
    /// <summary>Full path without trailing separator (kept on a root); null for empty, relative or invalid paths.</summary>
    public static string? TryNormalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Path.IsPathFullyQualified(path)
                ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))
                : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    public static bool IsUnderOrEqual(string path, string root)
    {
        var child = TryNormalize(path);
        var parent = TryNormalize(root);
        if (child is null || parent is null)
        {
            return false;
        }

        if (child.Equals(parent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar;
        return child.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
