using System.Diagnostics;
using Microsoft.Extensions.Logging;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.RecentFiles.IO;

/// <summary>
/// One <see cref="FileSystemWatcher"/> per folder. Events are collected and emitted as one batch
/// after a quiet period (debounce), at the latest after the max wait.
/// </summary>
public sealed class FileSystemFolderWatcher : IFolderWatcher
{
    private static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DefaultMaxWait = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly ILogger<FileSystemFolderWatcher> _logger;
    private readonly TimeSpan _debounce;
    private readonly TimeSpan _maxWait;
    private readonly Timer _timer;
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private long _batchStarted;
    private bool _disposed;

    public FileSystemFolderWatcher(
        ILogger<FileSystemFolderWatcher> logger,
        TimeSpan? debounce = null,
        TimeSpan? maxWait = null)
    {
        _logger = logger;
        _debounce = debounce ?? DefaultDebounce;
        _maxWait = maxWait ?? DefaultMaxWait;
        _timer = new Timer(_ => Flush());
    }

    public event EventHandler<IReadOnlyList<string>>? FilesChanged;

    public void Watch(IReadOnlyCollection<string> folders)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            StopWatchers();
            _pending.RemoveWhere(path => !folders.Any(folder => PathUtil.IsUnderOrEqual(path, folder)));

            foreach (var folder in folders)
            {
                FileSystemWatcher? watcher = null;
                try
                {
                    watcher = new FileSystemWatcher(folder)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    };
                    watcher.Created += OnChanged;
                    watcher.Changed += OnChanged;
                    watcher.Renamed += OnRenamed;
                    watcher.Error += OnError;
                    _watchers.Add(watcher);
                    watcher.EnableRaisingEvents = true;
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
                {
                    if (watcher is not null)
                    {
                        _watchers.Remove(watcher);
                        watcher.Dispose();
                    }

                    _logger.LogWarning(ex, "Cannot watch folder '{Folder}'", folder);
                }
            }
        }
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
            StopWatchers();
            _pending.Clear();
            _timer.Dispose();
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e) => Add(sender, e.FullPath);

    private void OnRenamed(object sender, RenamedEventArgs e) => Add(sender, e.FullPath);

    private void OnError(object sender, ErrorEventArgs e) =>
        _logger.LogWarning(e.GetException(), "Folder watcher error; some changes may be missed");

    private void Add(object sender, string path)
    {
        lock (_gate)
        {
            // A late event of a stopped watcher is ignored.
            if (_disposed || sender is not FileSystemWatcher watcher || !_watchers.Contains(watcher))
            {
                return;
            }

            if (_pending.Count == 0)
            {
                _batchStarted = Stopwatch.GetTimestamp();
            }

            _pending.Add(path);

            var left = _maxWait - Stopwatch.GetElapsedTime(_batchStarted);
            var due = left < _debounce ? left : _debounce;
            _timer.Change(due > TimeSpan.Zero ? due : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    private void Flush()
    {
        string[] batch;
        lock (_gate)
        {
            if (_disposed || _pending.Count == 0)
            {
                return;
            }

            batch = _pending.ToArray();
            _pending.Clear();
        }

        try
        {
            FilesChanged?.Invoke(this, batch);
        }
        catch (Exception ex)
        {
            // Timer thread: an escaping exception would end the process.
            _logger.LogError(ex, "Handling changed files failed");
        }
    }

    private void StopWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Created -= OnChanged;
            watcher.Changed -= OnChanged;
            watcher.Renamed -= OnRenamed;
            watcher.Error -= OnError;
            watcher.Dispose();
        }

        _watchers.Clear();
    }
}
