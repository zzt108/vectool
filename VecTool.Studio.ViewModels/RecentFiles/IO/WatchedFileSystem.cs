using Microsoft.Extensions.Logging;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.RecentFiles.IO;

/// <summary><see cref="IWatchedFileSystem"/> over System.IO.</summary>
public sealed class WatchedFileSystem : IWatchedFileSystem
{
    private readonly ILogger<WatchedFileSystem> _logger;

    public WatchedFileSystem(ILogger<WatchedFileSystem> logger) => _logger = logger;

    public IEnumerable<string> EnumerateFiles(string folder, IReadOnlyCollection<string> excludedFolderNames)
    {
        var excluded = new HashSet<string>(excludedFolderNames, StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(folder));
        var isRoot = true;

        while (pending.TryPop(out var directory))
        {
            FileSystemInfo[] entries;
            try
            {
                entries = directory.GetFileSystemInfos();
            }
            catch (Exception ex) when (!isRoot && ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Skipping inaccessible folder '{Folder}'", directory.FullName);
                continue;
            }

            isRoot = false;
            foreach (var entry in entries)
            {
                if (entry is not DirectoryInfo sub)
                {
                    yield return entry.FullName;
                }
                // Junctions and symlinks are not entered: they can loop.
                else if (!excluded.Contains(sub.Name) && !sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    pending.Push(sub);
                }
            }
        }
    }

    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public long GetLength(string path) => new FileInfo(path).Length;

    public DateTimeOffset GetTimestamp(string path)
    {
        var created = File.GetCreationTimeUtc(path);
        var written = File.GetLastWriteTimeUtc(path);
        return new DateTimeOffset(created > written ? created : written, TimeSpan.Zero);
    }
}
