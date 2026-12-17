using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests.Fakes;

/// <summary>In-memory files; a folder exists when added or when a file is under it.</summary>
internal sealed class FakeWatchedFileSystem : IWatchedFileSystem
{
    private readonly Dictionary<string, (long Length, DateTimeOffset Timestamp)> _files = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ThrowingFolders { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Folders that report as not existing even though files lie under them ("access denied").</summary>
    public HashSet<string> UnlistableFolders { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ThrowingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Roots (a folder or a share) whose files count as network paths.</summary>
    public HashSet<string> NetworkRoots { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> EnumeratedFolders { get; } = new();

    /// <summary>Every path <see cref="FileExists"/> was asked about (guard with lock when read from a worker).</summary>
    public List<string> FileExistsCalls { get; } = new();

    /// <summary>Runs at the start of an enumeration, on the worker thread.</summary>
    public Action<string>? OnEnumerate { get; set; }

    public void AddFile(string path, DateTimeOffset timestamp, long length = 10) => _files[path] = (length, timestamp);

    public void Delete(string path) => _files.Remove(path);

    public IEnumerable<string> EnumerateFiles(string folder, IReadOnlyCollection<string> excludedFolderNames)
    {
        EnumeratedFolders.Add(folder);
        OnEnumerate?.Invoke(folder);
        if (ThrowingFolders.Contains(folder))
        {
            throw new IOException("folder");
        }

        return _files.Keys
            .Where(path => PathUtil.IsUnderOrEqual(path, folder))
            .Where(path => !path[folder.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries)
                .SkipLast(1)
                .Any(segment => excludedFolderNames.Contains(segment, StringComparer.OrdinalIgnoreCase)))
            .ToList();
    }

    // Throwing files fail here, so a test can break one file of a batch.
    public bool FileExists(string path)
    {
        lock (FileExistsCalls)
        {
            FileExistsCalls.Add(path);
        }

        return ThrowingFiles.Contains(path) ? throw new InvalidOperationException("file") : _files.ContainsKey(path);
    }

    public bool DirectoryExists(string path) =>
        !UnlistableFolders.Contains(path) && (Folders.Contains(path) || _files.Keys.Any(file => PathUtil.IsUnderOrEqual(file, path)));

    public bool IsNetworkPath(string path) =>
        NetworkRoots.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase));

    public long GetLength(string path) => _files.TryGetValue(path, out var f) ? f.Length : throw new FileNotFoundException(path);

    public DateTimeOffset GetTimestamp(string path) => _files.TryGetValue(path, out var f) ? f.Timestamp : throw new FileNotFoundException(path);
}
