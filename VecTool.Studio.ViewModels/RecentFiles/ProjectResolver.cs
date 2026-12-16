using VecTool.Configuration;
using VecTool.RecentFiles;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Finds the profile ("project") a recent file belongs to.</summary>
public static class ProjectResolver
{
    public static string? Resolve(RecentFileInfo file, IReadOnlyDictionary<string, VectorStoreConfig> profiles)
    {
        var ordered = profiles.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase).ToList();

        // Pass 1: the folders the file was generated from.
        foreach (var (name, config) in ordered)
        {
            var roots = (config.FolderPaths ?? new List<string>()).Concat(config.WatchedFolders).ToList();
            if (file.SourceFolders.Any(source => roots.Any(root => PathUtil.IsUnderOrEqual(source, root))))
            {
                return name;
            }
        }

        // Pass 2: the location of the file itself, watched folders only.
        foreach (var (name, config) in ordered)
        {
            if (config.WatchedFolders.Any(root => PathUtil.IsUnderOrEqual(file.FilePath, root)))
            {
                return name;
            }
        }

        return null;
    }
}
