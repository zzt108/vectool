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
    private readonly ShellState _state;
    private readonly ILogger<RecentFilesViewModel> _logger;

    private List<RecentFileItemViewModel> _rows = new();
    private int _refreshPending;
    private bool _refreshDeferred;
    private bool _isDragging;

    public RecentFilesViewModel(
        IRecentFilesManager manager,
        FolderProfileViewModel profiles,
        IWatchedFileSystem files,
        IFileShellService shell,
        IDialogService dialogs,
        IUiDispatcher dispatcher,
        ShellState state,
        WatchedFolderService watchedFolders,
        ILogger<RecentFilesViewModel> logger)
    {
        _manager = manager;
        _profiles = profiles;
        _files = files;
        _shell = shell;
        _dialogs = dialogs;
        _dispatcher = dispatcher;
        _state = state;
        _logger = logger;

        _state.PropertyChanged += OnShellStateChanged;
        _profiles.ProfilesChanged += OnProfilesChanged;
        watchedFolders.FilesRegistered += (_, _) => RequestRefresh();

        RebuildProjectFilters();
        Rebuild();
    }

    public ObservableCollection<RecentFileItemViewModel> Items { get; } = new();

    /// <summary>A null entry stands for "All projects".</summary>
    public ObservableCollection<string?> ProjectFilters { get; } = new();

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private string? _selectedProjectFilter;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand), nameof(ShowInExplorerCommand), nameof(CopyPathCommand), nameof(RemoveCommand))]
    private RecentFileItemViewModel? _selectedItem;

    public string StatusText => $"{Items.Count} files";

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

    public void AddDroppedFiles(IEnumerable<string> paths)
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

                long length;
                try
                {
                    length = _files.GetLength(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    length = 0;
                }

                var type = RecentFileType.Unknown.MapExtensionToType(Path.GetExtension(path), Path.GetFileName(path));
                batch.Add(new RecentFileRegistration(path, type, sources, length, DateTime.UtcNow));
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
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving dropped files failed");
            _ = _dialogs.ShowMessageAsync("Error", $"Failed to add files to the list:\n{ex.Message}", MessageType.Error);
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
    private async Task OpenFileAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "OpenFile");

        var path = SelectedItem?.FilePath;
        if (path is null)
        {
            return;
        }

        try
        {
            if (!_files.FileExists(path))
            {
                await _dialogs.ShowMessageAsync("File Not Found", $"File not found:\n{path}", MessageType.Warning);
                return;
            }

            _shell.OpenFile(path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Opening '{Path}' failed", path);
            await _dialogs.ShowMessageAsync("Error", $"Failed to open file:\n{ex.Message}", MessageType.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task ShowInExplorerAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "ShowInExplorer");

        var path = SelectedItem?.FilePath;
        if (path is null)
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is null || !_files.DirectoryExists(directory))
            {
                await _dialogs.ShowMessageAsync("Directory Not Found", $"Directory not found:\n{directory}", MessageType.Warning);
                return;
            }

            _shell.ShowInExplorer(path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Showing '{Path}' in Explorer failed", path);
            await _dialogs.ShowMessageAsync("Error", $"Failed to show in Explorer:\n{ex.Message}", MessageType.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task CopyPathAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "CopyPath");

        var path = SelectedItem?.FilePath;
        if (path is null)
        {
            return;
        }

        try
        {
            await _shell.CopyTextAsync(path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Copying path '{Path}' failed", path);
            await _dialogs.ShowMessageAsync("Error", $"Failed to copy path:\n{ex.Message}", MessageType.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task RemoveAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "RemoveRecentFile");

        var path = SelectedItem?.FilePath;
        if (path is null)
        {
            return;
        }

        try
        {
            _manager.RemoveFile(path);
            RequestRefresh();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Removing '{Path}' from the list failed", path);
            await _dialogs.ShowMessageAsync("Error", $"Failed to remove file from list:\n{ex.Message}", MessageType.Error);
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilters();

    partial void OnSelectedProjectFilterChanged(string? value) => ApplyFilters();

    private void OnShellStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellState.IsBusy) && !_state.IsBusy)
        {
            RequestRefresh();
        }
    }

    private void OnProfilesChanged(object? sender, EventArgs e)
    {
        RebuildProjectFilters();
        RequestRefresh();
    }

    private void RebuildProjectFilters()
    {
        var selected = SelectedProjectFilter;

        ProjectFilters.Clear();
        ProjectFilters.Add(null);
        foreach (var name in _profiles.AllProfiles.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            ProjectFilters.Add(name);
        }

        SelectedProjectFilter = selected is not null && ProjectFilters.Contains(selected) ? selected : null;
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

    private void Rebuild()
    {
        try
        {
            _rows = _manager.GetRecentFiles()
                .Select(file => new RecentFileItemViewModel(
                    file,
                    ProjectResolver.Resolve(file, _profiles.AllProfiles),
                    _files.FileExists(file.FilePath)))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the recent files list failed");
            return;
        }

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var selectedPath = SelectedItem?.FilePath;
        var selectedPaths = SelectedRows.Select(row => row.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var text = FilterText?.Trim() ?? string.Empty;
        var project = SelectedProjectFilter;

        Items.Clear();
        foreach (var row in _rows)
        {
            if ((project is null || row.Project == project)
                && row.FileName.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                Items.Add(row);
            }
        }

        SelectedRows = Items.Where(row => selectedPaths.Contains(row.FilePath)).ToList();
        SelectedItem = selectedPath is null
            ? null
            : Items.FirstOrDefault(row => row.FilePath.Equals(selectedPath, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(StatusText));
        SelectionRestored?.Invoke(this, EventArgs.Empty);
    }
}
