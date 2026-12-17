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
                else if (!ExcludedFolderRule.IsExcludedName(sub.Name, excludedFolderNames) && !sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    pending.Push(sub);
                }
            }
        }
    }

    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool IsNetworkPath(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            // Forward and mixed slashes mean the same as backslashes.
            var normalized = path.Replace('/', '\\');

            // UNC is decided by its shape: no round trip to the server.
            if (normalized.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (normalized.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                normalized = normalized[4..];   // \\?\Z:\... is a drive path in long form
            }
            else if (normalized.StartsWith(@"\\", StringComparison.Ordinal) && !normalized.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                return true;
            }

            // Mapped drive: GetDriveType only reads local drive info.
            return normalized.Length >= 2 && normalized[1] == ':' && char.IsAsciiLetter(normalized[0])
                && new DriveInfo(normalized[..1]).DriveType == DriveType.Network;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public long GetLength(string path) => new FileInfo(path).Length;

    public DateTimeOffset GetTimestamp(string path)
    {
        var created = File.GetCreationTimeUtc(path);
        var written = File.GetLastWriteTimeUtc(path);
        return new DateTimeOffset(created > written ? created : written, TimeSpan.Zero);
    }
}
