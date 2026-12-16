namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>A file below an excluded folder name is not listed.</summary>
public static class ExcludedFolderRule
{
    /// <summary>Excluded in every watched folder, whatever the profiles say.</summary>
    public static readonly IReadOnlyList<string> AlwaysExcluded = new[] { ".git", "node_modules" };

    public static bool IsExcludedName(string folderName, IEnumerable<string> names) =>
        names.Contains(folderName, StringComparer.OrdinalIgnoreCase);

    /// <summary>Only the folders below <paramref name="root"/> count, not the root's own path or the file name.</summary>
    public static bool IsUnderExcludedFolder(string root, string path, IEnumerable<string> names) =>
        Path.GetRelativePath(root, path)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .SkipLast(1)
            .Any(segment => IsExcludedName(segment, names));
}
