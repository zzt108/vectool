namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Path comparison shared by project resolution, root lookup and duplicate checks.</summary>
public static class PathUtil
{
    /// <summary>Variables <see cref="ContractKnownFolders(string)"/> may put into a stored path.</summary>
    public static IReadOnlyList<string> KnownFolderVariables { get; } = new[] { "LOCALAPPDATA", "APPDATA", "USERPROFILE" };

    /// <summary>Environment variables expanded, then the full path without trailing separator (kept on a root); null for empty, relative or invalid paths.</summary>
    public static string? TryNormalize(string? path)
    {
        // ExpandEnvironmentVariables cuts a path at '\0', which would turn an invalid path into a valid one.
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0'))
        {
            return null;
        }

        try
        {
            path = Environment.ExpandEnvironmentVariables(path);
            return Path.IsPathFullyQualified(path)
                ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))
                : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>The normalized path with the longest matching known folder of this process replaced by <c>%NAME%</c>.</summary>
    public static string ContractKnownFolders(string path) =>
        ContractKnownFolders(path, KnownFolderVariables.Select(name => (name, Environment.GetEnvironmentVariable(name))));

    /// <summary>
    /// The normalized path with the longest matching variable value (at a segment boundary, case ignored) replaced by <c>%NAME%</c>;
    /// the rest keeps its case. A path that cannot be normalized or matches no value is returned unchanged.
    /// </summary>
    public static string ContractKnownFolders(string path, IEnumerable<(string Name, string? Value)> variables)
    {
        var full = TryNormalize(path);
        if (full is null)
        {
            return path;
        }

        var best = variables
            .Select(variable => (variable.Name, Value: TryNormalize(variable.Value)))
            .Where(variable => variable.Value is not null
                && !Path.EndsInDirectorySeparator(variable.Value)
                && IsUnderOrEqual(full, variable.Value))
            .OrderByDescending(variable => variable.Value!.Length)
            .FirstOrDefault();

        return best.Value is null ? full : $"%{best.Name}%{full[best.Value.Length..]}";
    }

    public static bool IsUnderOrEqual(string path, string root)
    {
        var child = TryNormalize(path);
        var parent = TryNormalize(root);
        return child is not null && parent is not null && IsUnderOrEqualNormalized(child, parent);
    }

    /// <summary>The prefix check of <see cref="IsUnderOrEqual"/> for paths that <see cref="TryNormalize"/> already returned.</summary>
    public static bool IsUnderOrEqualNormalized(string child, string parent)
    {
        if (child.Equals(parent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar;
        return child.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
