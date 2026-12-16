using Microsoft.Extensions.Logging;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>
/// Keeps the watcher on the watched folders of all profiles, scans them and lists new or changed files.
/// All work runs on one serial worker; profiles are read only on the UI thread.
/// </summary>
public sealed class WatchedFolderService : IDisposable
{
    private static readonly string[] AlwaysExcluded = { ".git", "node_modules" };

    private readonly IFolderWatcher _watcher;
    private readonly IWatchedFileSystem _files;
    private readonly IRecentFilesManager _recentFiles;
    private readonly RecentFilesConfig _config;
    private readonly WatchedFileFilter _filter;
    private readonly TimeProvider _time;
    private readonly FolderProfileViewModel _profiles;
    private readonly ILogger<WatchedFolderService> _logger;

    // _gate guards _states, _tail, _disposed and makes "not cancelled, then register" atomic.
    private readonly object _gate = new();
    private readonly Dictionary<string, FolderState> _states = new(StringComparer.OrdinalIgnoreCase);
    private Task _tail = Task.CompletedTask;
    private bool _started;
    private volatile bool _disposed;

    // Worker only.
    private Snapshot _current = new(Array.Empty<FolderState>(), Array.Empty<string>());

    public WatchedFolderService(
        IFolderWatcher watcher,
        IWatchedFileSystem files,
        IRecentFilesManager recentFiles,
        RecentFilesConfig config,
        WatchedFileFilter filter,
        TimeProvider time,
        FolderProfileViewModel profiles,
        ILogger<WatchedFolderService> logger)
    {
        _watcher = watcher;
        _files = files;
        _recentFiles = recentFiles;
        _config = config;
        _filter = filter;
        _time = time;
        _profiles = profiles;
        _logger = logger;
    }

    /// <summary>Raised on the worker thread, once per scan or batch that registered something.</summary>
    public event EventHandler? FilesRegistered;

    /// <summary>Call once, on the UI thread.</summary>
    public void Start()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;
        _profiles.ProfilesChanged += OnProfilesChanged;
        _watcher.FilesChanged += OnFilesChanged;
        _logger.LogInformation("Watched folder service started");
        QueueSnapshot();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var state in _states.Values)
            {
                state.Cancellation.Cancel();
            }
        }

        _profiles.ProfilesChanged -= OnProfilesChanged;
        _watcher.FilesChanged -= OnFilesChanged;
        _watcher.Dispose();
    }

    /// <summary>Test hook: completes when all queued work is done.</summary>
    internal Task WhenIdleAsync()
    {
        lock (_gate)
        {
            return _tail;
        }
    }

    private void OnProfilesChanged(object? sender, EventArgs e) => QueueSnapshot();

    private void OnFilesChanged(object? sender, IReadOnlyList<string> paths) => Enqueue(() => RegisterFiles(paths));

    // UI thread: the only place that reads the profiles.
    private void QueueSnapshot()
    {
        var configs = _profiles.AllProfiles.Values.ToList();
        var folders = configs
            .SelectMany(c => c.WatchedFolders)
            .Select(PathUtil.TryNormalize)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var excluded = configs
            .SelectMany(c => c.ExcludedFolders ?? new List<string>())
            .Concat(AlwaysExcluded)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Snapshot snapshot;
        lock (_gate)
        {
            // Cancelled here, not on the worker: a running scan must stop now.
            foreach (var removed in _states.Keys.Except(folders, StringComparer.OrdinalIgnoreCase).ToList())
            {
                _states[removed].Cancellation.Cancel();
                _states.Remove(removed);
            }

            foreach (var folder in folders)
            {
                _states.TryAdd(folder, new FolderState(folder));
            }

            snapshot = new Snapshot(folders.Select(f => _states[f]).ToList(), excluded);
        }

        Enqueue(() => Apply(snapshot));
    }

    private void Enqueue(Action work)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            // The caller's ExecutionContext (its LogCtx scope) must not flow into the worker's log lines.
            using (ExecutionContext.SuppressFlow())
            {
                _tail = _tail.ContinueWith(
                    _ => Run(work),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
            }
        }
    }

    private void Run(Action work)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            work();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Watched folder work failed");
        }
    }

    private void Apply(Snapshot snapshot)
    {
        var existing = new List<FolderState>();
        foreach (var state in snapshot.Folders)
        {
            if (state.Cancellation.IsCancellationRequested)
            {
                continue;
            }

            if (_files.DirectoryExists(state.Folder))
            {
                existing.Add(state);
            }
            else
            {
                state.Scanned = false;
                _logger.LogWarning("Watched folder '{Folder}' does not exist; skipped", state.Folder);
            }
        }

        _current = new Snapshot(existing, snapshot.ExcludedFolderNames);
        _watcher.Watch(existing.Select(s => s.Folder).ToList());
        Scan(existing.Where(s => !s.Scanned).ToList());
    }

    private void Scan(IReadOnlyList<FolderState> folders)
    {
        if (folders.Count == 0)
        {
            return;
        }

        var listed = ListedByPath(out var all);
        DateTimeOffset? cutoff = _config.RetentionDays > 0
            ? _time.GetUtcNow() - TimeSpan.FromDays(_config.RetentionDays)
            : null;
        DateTimeOffset? oldest = all.Count > 0 && all.Count >= _config.MaxCount
            ? all.Min(f => f.GeneratedAt)
            : null;

        // Keyed by path: nested watched folders see the same file.
        var candidates = new Dictionary<string, Candidate>(StringComparer.OrdinalIgnoreCase);
        foreach (var state in folders)
        {
            var token = state.Cancellation.Token;
            try
            {
                foreach (var path in _files.EnumerateFiles(state.Folder, _current.ExcludedFolderNames))
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }

                    if (candidates.ContainsKey(path) || !_filter.Matches(path))
                    {
                        continue;
                    }

                    try
                    {
                        var time = _files.GetTimestamp(path);
                        if (time < cutoff
                            || time < oldest
                            || (listed.TryGetValue(path, out var entry) && entry.GeneratedAt >= time))
                        {
                            continue;
                        }

                        candidates[path] = new Candidate(path, time, state);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Skipping '{Path}' in the scan", path);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Scanning watched folder '{Folder}' failed", state.Folder);
            }
        }

        var batch = new List<(RecentFileRegistration Registration, FolderState State)>();
        foreach (var candidate in candidates.Values.OrderByDescending(c => c.Time).Take(_config.MaxCount))
        {
            var registration = TryCreateRegistration(candidate.Path, listed, candidate.Time);
            if (registration is not null)
            {
                batch.Add((registration, candidate.State));
            }
        }

        foreach (var state in folders)
        {
            state.Scanned = true;
        }

        Register(batch);
    }

    private void RegisterFiles(IReadOnlyList<string> paths)
    {
        var listed = ListedByPath(out _);
        var batch = new List<(RecentFileRegistration Registration, FolderState State)>();

        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var state = FindRoot(path);
                if (state is null || !_filter.Matches(path) || IsExcluded(path, state.Folder) || !_files.FileExists(path))
                {
                    continue;
                }

                var registration = TryCreateRegistration(path, listed, time: null);
                if (registration is not null)
                {
                    batch.Add((registration, state));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Registering '{Path}' failed", path);
            }
        }

        Register(batch);
    }

    /// <summary>A listed entry keeps its type and source folders; the watched root is added to them.</summary>
    private RecentFileRegistration? TryCreateRegistration(
        string path,
        IReadOnlyDictionary<string, RecentFileInfo> listed,
        DateTimeOffset? time)
    {
        var root = FindRoot(path)?.Folder;
        if (root is null)
        {
            return null;
        }

        var existing = listed.GetValueOrDefault(path);
        var type = existing?.FileType
            ?? RecentFileType.Unknown.MapExtensionToType(Path.GetExtension(path), Path.GetFileName(path));
        var sources = (existing?.SourceFolders ?? new List<string>())
            .Append(root)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        long length;
        try
        {
            length = _files.GetLength(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            length = 0;
        }

        if (time is null)
        {
            try
            {
                time = _files.GetTimestamp(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                time = _time.GetUtcNow();
            }
        }

        return new RecentFileRegistration(path, type, sources, length, time.Value.UtcDateTime);
    }

    private void Register(IReadOnlyList<(RecentFileRegistration Registration, FolderState State)> batch)
    {
        int count;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var alive = batch
                .Where(b => !b.State.Cancellation.IsCancellationRequested)
                .Select(b => b.Registration)
                .ToList();
            count = alive.Count;
            if (count == 0)
            {
                return;
            }

            _recentFiles.RegisterGeneratedFiles(alive);
        }

        _logger.LogInformation("Registered {Count} files from watched folders", count);
        FilesRegistered?.Invoke(this, EventArgs.Empty);
    }

    private Dictionary<string, RecentFileInfo> ListedByPath(out IReadOnlyList<RecentFileInfo> all)
    {
        all = _recentFiles.GetRecentFiles();
        var byPath = new Dictionary<string, RecentFileInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in all)
        {
            byPath.TryAdd(file.FilePath, file);
        }

        return byPath;
    }

    /// <summary>The longest watched folder containing the path.</summary>
    private FolderState? FindRoot(string path) =>
        _current.Folders
            .Where(s => !s.Cancellation.IsCancellationRequested && PathUtil.IsUnderOrEqual(path, s.Folder))
            .MaxBy(s => s.Folder.Length);

    // Only the folders below the watched root count, as in the scan.
    private bool IsExcluded(string path, string root) =>
        Path.GetRelativePath(root, path)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .SkipLast(1)
            .Any(segment => _current.ExcludedFolderNames.Contains(segment, StringComparer.OrdinalIgnoreCase));

    private sealed class FolderState
    {
        public FolderState(string folder) => Folder = folder;

        public string Folder { get; }

        public CancellationTokenSource Cancellation { get; } = new();

        /// <summary>Worker only.</summary>
        public bool Scanned { get; set; }
    }

    private sealed record Snapshot(IReadOnlyList<FolderState> Folders, IReadOnlyList<string> ExcludedFolderNames);

    private sealed record Candidate(string Path, DateTimeOffset Time, FolderState State);
}
