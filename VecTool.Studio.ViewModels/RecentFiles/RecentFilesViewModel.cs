using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>The recent files list: rows, filters, actions on a file, drop and drag paths.</summary>
public sealed partial class RecentFilesViewModel : ObservableObject
{
    private readonly IRecentFilesManager _manager;
    private readonly FolderProfileViewModel _profiles;
    private readonly IWatchedFileSystem _files;
    private readonly IFileShellService _shell;
    private readonly IDialogService _dialogs;
    private readonly IUiDispatcher _dispatcher;
    private readonly IBackgroundRunner _background;
    private readonly ShellState _state;
    private readonly TimeProvider _time;
    private readonly ILogger<RecentFilesViewModel> _logger;

    private List<RecentFileItemViewModel> _rows = new();
    private int _refreshPending;
    private bool _refreshDeferred;
    private bool _isDragging;
    private bool _rebuildingProjectFilters;

    // Last known existence of network files (UI thread only); a path missing here counts as present.
    private readonly Dictionary<string, bool> _networkExists = new(StringComparer.OrdinalIgnoreCase);
    private int _networkCheckGeneration;
    private CancellationTokenSource? _networkCheck;

    // Paths of the last drop, checked against the filtered rows by the next rebuild.
    private HashSet<string>? _droppedPaths;
    private int _hiddenDropCount;

    public RecentFilesViewModel(
        IRecentFilesManager manager,
        FolderProfileViewModel profiles,
        IWatchedFileSystem files,
        IFileShellService shell,
        IDialogService dialogs,
        IUiDispatcher dispatcher,
        IBackgroundRunner background,
        ShellState state,
        WatchedFolderService watchedFolders,
        TimeProvider time,
        ILogger<RecentFilesViewModel> logger)
    {
        _manager = manager;
        _profiles = profiles;
        _files = files;
        _shell = shell;
        _dialogs = dialogs;
        _dispatcher = dispatcher;
        _background = background;
        _state = state;
        _time = time;
        _logger = logger;

        _state.PropertyChanged += OnShellStateChanged;
        _profiles.ProfilesChanged += OnProfilesChanged;
        watchedFolders.FilesRegistered += (_, _) => RequestRefresh();

        Rebuild();
    }

    public ObservableCollection<RecentFileItemViewModel> Items { get; } = new();

    /// <summary><see cref="ProjectFilterOption.All"/> first, then the projects of the current rows.</summary>
    public ObservableCollection<ProjectFilterOption> ProjectFilters { get; } = new() { ProjectFilterOption.All };

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private ProjectFilterOption? _selectedProjectFilter = ProjectFilterOption.All;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand), nameof(OpenWithCommand), nameof(ShowInExplorerCommand), nameof(CopyPathCommand), nameof(RemoveCommand))]
    private RecentFileItemViewModel? _selectedItem;

    public string StatusText => _hiddenDropCount > 0
        ? $"{Items.Count} of {_rows.Count} files shown ({_hiddenDropCount} added, hidden by the filter)"
        : $"{Items.Count} files";

    /// <summary>The view's multi-selection; set by the view, restored by path after a rebuild.</summary>
    public IReadOnlyList<RecentFileItemViewModel> SelectedRows { get; set; } = Array.Empty<RecentFileItemViewModel>();

    /// <summary>Raised after a rebuild so the view can select <see cref="SelectedRows"/> again.</summary>
    public event EventHandler? SelectionRestored;

    /// <summary>Set by the view while a drag is in progress; refreshes wait until it ends.</summary>
    public bool IsDragging
    {
        get => _isDragging;
        set
        {
            _isDragging = value;
            if (!value && _refreshDeferred)
            {
                _refreshDeferred = false;
                Rebuild();
            }
        }
    }

    /// <summary>Safe from any thread; requests before the dispatcher turn are merged.</summary>
    public void RequestRefresh()
    {
        if (Interlocked.Exchange(ref _refreshPending, 1) == 0)
        {
            _dispatcher.Post(RunPendingRefresh);
        }
    }

    /// <summary>Registers existing dropped files; completes after the error dialog (if any) was closed.</summary>
    public async Task AddDroppedFilesAsync(IEnumerable<string> paths)
    {
        using Props p = _logger.SetContext().Add("CommandName", "AddDroppedFiles");

        var sources = _profiles.SelectedProfile is null
            ? new List<string>()
            : new List<string>(_profiles.CurrentConfig.FolderPaths ?? new List<string>());
        var batch = new List<RecentFileRegistration>();

        foreach (var path in paths)
        {
            try
            {
                if (!_files.FileExists(path))
                {
                    continue;
                }

                batch.Add(RecentFileRegistrations.Create(_files, path, sources, _time.GetUtcNow()));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Adding dropped file '{Path}' failed", path);
            }
        }

        if (batch.Count == 0)
        {
            return;
        }

        try
        {
            _manager.RegisterGeneratedFiles(batch);
            _droppedPaths = batch.Select(r => r.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _logger.LogInformation("Added {Count} dropped files", batch.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving dropped files failed");
            RequestRefresh();
            await _dialogs.ShowMessageAsync("Error", $"Failed to add files to the list:\n{ex.Message}", MessageType.Error);
            return;
        }

        RequestRefresh();
    }

    /// <summary>Paths that can be dragged out: existing files only.</summary>
    public IReadOnlyList<string> GetDragPaths(IEnumerable<RecentFileItemViewModel> selected) =>
        selected.Where(row => row.Exists).Select(row => row.FilePath).ToList();

    [RelayCommand]
    private void Refresh() => RequestRefresh();

    private bool HasSelection() => SelectedItem is not null;

    private bool CanOpenFile() => SelectedItem is { Exists: true };

    [RelayCommand(CanExecute = nameof(CanOpenFile))]
    private Task OpenFileAsync() => RunOnSelectedAsync("OpenFile", "Failed to open file", async path =>
    {
        if (!_files.FileExists(path))
        {
            await _dialogs.ShowMessageAsync("File Not Found", $"File not found:\n{path}", MessageType.Warning);
            return;
        }

        _shell.OpenFile(path);
        _logger.LogInformation("Opened '{Path}'", path);
    });

    [RelayCommand(CanExecute = nameof(CanOpenFile))]
    private Task OpenWithAsync() => RunOnSelectedAsync("OpenWith", "Failed to open file", async path =>
    {
        if (!_files.FileExists(path))
        {
            await _dialogs.ShowMessageAsync("File Not Found", $"File not found:\n{path}", MessageType.Warning);
            return;
        }

        _shell.OpenWith(path);
        _logger.LogInformation("Opened '{Path}' with a chosen app", path);
    });

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task ShowInExplorerAsync() => RunOnSelectedAsync("ShowInExplorer", "Failed to show in Explorer", async path =>
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is null || !_files.DirectoryExists(directory))
        {
            await _dialogs.ShowMessageAsync("Directory Not Found", $"Directory not found:\n{directory}", MessageType.Warning);
            return;
        }

        _shell.ShowInExplorer(path);
        _logger.LogInformation("Showed '{Path}' in Explorer", path);
    });

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task CopyPathAsync() => RunOnSelectedAsync("CopyPath", "Failed to copy path", async path =>
    {
        await _shell.CopyTextAsync(path);
        _logger.LogInformation("Copied path '{Path}'", path);
    });

    /// <summary>Removes every selected row; without a multi-selection, the selected item.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task RemoveAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "RemoveRecentFile");

        // Taken before removing: a rebuild replaces the rows.
        var paths = SelectedRows.Select(row => row.FilePath).ToList();
        if (paths.Count == 0 && SelectedItem is not null)
        {
            paths.Add(SelectedItem.FilePath);
        }

        if (paths.Count == 0)
        {
            return;
        }

        var current = string.Empty;
        try
        {
            foreach (var path in paths)
            {
                current = path;
                _manager.RemoveFile(path);
                _logger.LogInformation("Removed '{Path}' from the list", path);
            }

            RequestRefresh();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove file from list: '{Path}'", current);

            // The rows removed before the failure must disappear.
            RequestRefresh();
            await _dialogs.ShowMessageAsync("Error", $"Failed to remove file from list:\n{ex.Message}", MessageType.Error);
        }
    }

    /// <summary>Runs a command on the selected file; a failure is logged and shown as "<paramref name="failure"/>:".</summary>
    private async Task RunOnSelectedAsync(string commandName, string failure, Func<string, Task> action)
    {
        using Props p = _logger.SetContext().Add("CommandName", commandName);

        var path = SelectedItem?.FilePath;
        if (path is null)
        {
            return;
        }

        try
        {
            await action(path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Failure}: '{Path}'", failure, path);
            await _dialogs.ShowMessageAsync("Error", $"{failure}:\n{ex.Message}", MessageType.Error);
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilters();

    partial void OnSelectedProjectFilterChanged(ProjectFilterOption? value)
    {
        if (_rebuildingProjectFilters)
        {
            return;
        }

        if (value is null)
        {
            // The ComboBox clears its selection while its items are replaced: treat it as All.
            SelectedProjectFilter = ProjectFilterOption.All;
            return;
        }

        ApplyFilters();
    }

    private void OnShellStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellState.IsBusy) && !_state.IsBusy)
        {
            RequestRefresh();
        }
    }

    private void OnProfilesChanged(object? sender, EventArgs e) => RequestRefresh();

    /// <summary>All + the distinct projects of the rows; replaced only when the names change, selection kept by name.</summary>
    private void RebuildProjectFilters()
    {
        var names = _rows
            .Select(row => row.Project)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (ProjectFilters.Skip(1).Select(option => option.Name!).SequenceEqual(names, StringComparer.Ordinal))
        {
            return;
        }

        var selectedName = SelectedProjectFilter?.Name;
        _rebuildingProjectFilters = true;
        try
        {
            ProjectFilters.Clear();
            ProjectFilters.Add(ProjectFilterOption.All);
            foreach (var name in names)
            {
                ProjectFilters.Add(ProjectFilterOption.For(name));
            }

            SelectedProjectFilter = ProjectFilters.FirstOrDefault(option => option.Name is not null && option.Name == selectedName)
                ?? ProjectFilterOption.All;
        }
        finally
        {
            _rebuildingProjectFilters = false;
        }
    }

    private void RunPendingRefresh()
    {
        Interlocked.Exchange(ref _refreshPending, 0);
        if (_isDragging)
        {
            _refreshDeferred = true;
            return;
        }

        Rebuild();
    }

    /// <summary>
    /// Local files are checked at once; network files are shown with their last known state (present until a
    /// background check says otherwise) so the UI thread never waits on a share.
    /// </summary>
    private void Rebuild(bool checkNetwork = true)
    {
        var pending = new List<string>();
        try
        {
            var files = _manager.GetRecentFiles();
            var resolver = ProjectResolver.Create(_profiles.AllProfiles);
            _rows = files
                .Select(file =>
                {
                    bool exists;
                    if (_files.IsNetworkPath(file.FilePath))
                    {
                        exists = _networkExists.GetValueOrDefault(file.FilePath, true);
                        pending.Add(file.FilePath);
                    }
                    else
                    {
                        exists = _files.FileExists(file.FilePath);
                    }

                    return new RecentFileItemViewModel(file, resolver.Resolve(file), exists);
                })
                .ToList();
            var current = new HashSet<string>(pending, StringComparer.OrdinalIgnoreCase);
            foreach (var stale in _networkExists.Keys.Where(path => !current.Contains(path)).ToList())
            {
                _networkExists.Remove(stale);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the recent files list failed");
            return;
        }

        RebuildProjectFilters();
        ApplyFilters();

        if (checkNetwork)
        {
            StartNetworkCheck(pending);
        }
    }

    /// <summary>Cancels the running check (its results become stale) and starts a new one for <paramref name="pending"/>.</summary>
    private void StartNetworkCheck(IReadOnlyList<string> pending)
    {
        _networkCheck?.Cancel();
        _networkCheck?.Dispose();
        _networkCheck = null;
        var generation = ++_networkCheckGeneration;
        if (pending.Count == 0)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _networkCheck = cts;
        var token = cts.Token;
        _background.Run(() => CheckNetwork(pending, token, generation));
    }

    /// <summary>
    /// Worker thread: touches only the file system seam and its own locals. A share whose root cannot be listed and
    /// whose first file is missing counts as unreachable: all its files are missing, with no further per-file calls.
    /// </summary>
    private void CheckNetwork(IReadOnlyList<string> pending, CancellationToken token, int generation)
    {
        try
        {
            var results = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var share in pending.GroupBy(path => Path.GetPathRoot(path) ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                var paths = share.ToList();
                bool? first = null;
                var reachable = _files.DirectoryExists(share.Key);
                if (!reachable)
                {
                    // Directory.Exists is also false on "access denied": the first file tells the two cases apart.
                    first = _files.FileExists(paths[0]);
                    reachable = first.Value;
                }

                for (var i = 0; i < paths.Count; i++)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    results[paths[i]] = reachable && (i == 0 && first.HasValue ? first.Value : _files.FileExists(paths[i]));
                }
            }

            if (token.IsCancellationRequested)
            {
                return;
            }

            _dispatcher.Post(() => ApplyNetworkResults(generation, results));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Checking {Count} network files failed; the rows keep their last state", pending.Count);
        }
    }

    /// <summary>UI thread. Rebuilds (without a new check: no loop) only when a result differs from what the rows show.</summary>
    private void ApplyNetworkResults(int generation, IReadOnlyDictionary<string, bool> results)
    {
        if (generation != _networkCheckGeneration)
        {
            return;
        }

        var changed = false;
        foreach (var (path, exists) in results)
        {
            if (_networkExists.GetValueOrDefault(path, true) != exists)
            {
                changed = true;
            }

            _networkExists[path] = exists;
        }

        if (!changed)
        {
            return;
        }

        if (_isDragging)
        {
            _refreshDeferred = true;
            return;
        }

        Rebuild(checkNetwork: false);
    }

    private void ApplyFilters()
    {
        var selectedPath = SelectedItem?.FilePath;
        var selectedPaths = SelectedRows.Select(row => row.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var text = FilterText?.Trim() ?? string.Empty;
        var project = SelectedProjectFilter?.Name;

        Items.Clear();
        foreach (var row in _rows)
        {
            if ((project is null || row.Project == project)
                && row.FileName.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                Items.Add(row);
            }
        }

        _hiddenDropCount = _droppedPaths is null
            ? 0
            : _droppedPaths.Count(path => !Items.Any(row => row.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase)));
        _droppedPaths = null;

        SelectedRows = Items.Where(row => selectedPaths.Contains(row.FilePath)).ToList();
        SelectedItem = selectedPath is null
            ? null
            : Items.FirstOrDefault(row => row.FilePath.Equals(selectedPath, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(StatusText));
        SelectionRestored?.Invoke(this, EventArgs.Empty);
    }
}
