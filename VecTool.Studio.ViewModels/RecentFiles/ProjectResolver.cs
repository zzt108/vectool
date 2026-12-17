using VecTool.Configuration;
using VecTool.RecentFiles;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>
/// Finds the profile ("project") a recent file belongs to. <see cref="Create"/> normalizes the profile roots once,
/// so resolving many files does not repeat that work per file and root.
/// </summary>
public sealed class ProjectResolver
{
    private readonly List<(string Name, List<string> AllRoots, List<string> WatchedRoots)> _profiles;

    private ProjectResolver(List<(string Name, List<string> AllRoots, List<string> WatchedRoots)> profiles) => _profiles = profiles;

    /// <summary>Profiles ordered by name; roots that cannot be normalized (empty, relative, invalid) are dropped.</summary>
    public static ProjectResolver Create(IReadOnlyDictionary<string, VectorStoreConfig> profiles) =>
        new(profiles
            .OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .Select(p =>
            {
                var watched = NormalizeAll(p.Value.WatchedFolders);
                var all = NormalizeAll(p.Value.FolderPaths).Concat(watched).ToList();
                return (p.Key, all, watched);
            })
            .ToList());

    public static string? Resolve(RecentFileInfo file, IReadOnlyDictionary<string, VectorStoreConfig> profiles) =>
        Create(profiles).Resolve(file);

    public string? Resolve(RecentFileInfo file)
    {
        // Pass 1: the folders the file was generated from.
        var sources = NormalizeAll(file.SourceFolders);
        foreach (var (name, allRoots, _) in _profiles)
        {
            if (sources.Any(source => allRoots.Any(root => PathUtil.IsUnderOrEqualNormalized(source, root))))
            {
                return name;
            }
        }

        // Pass 2: the location of the file itself, watched folders only.
        var path = PathUtil.TryNormalize(file.FilePath);
        if (path is null)
        {
            return null;
        }

        foreach (var (name, _, watchedRoots) in _profiles)
        {
            if (watchedRoots.Any(root => PathUtil.IsUnderOrEqualNormalized(path, root)))
            {
                return name;
            }
        }

        return null;
    }

    private static List<string> NormalizeAll(IEnumerable<string>? paths) =>
        (paths ?? Enumerable.Empty<string>())
            .Select(PathUtil.TryNormalize)
            .OfType<string>()
            .ToList();
}
