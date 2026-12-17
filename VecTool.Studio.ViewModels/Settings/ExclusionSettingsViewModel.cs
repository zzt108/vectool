using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.Settings;

/// <summary>One preset checkbox of the Settings tab.</summary>
public sealed partial class PresetRowViewModel : ObservableObject
{
    private readonly Action _changed;

    public PresetRowViewModel(
        string name, bool isChecked, bool isSuggested, bool updateAvailable, IAsyncRelayCommand<string?> updateCommand, Action changed)
    {
        Name = name;
        UpdateCommand = updateCommand;
        _isChecked = isChecked;
        _isSuggested = isSuggested;
        _updateAvailable = updateAvailable;
        _changed = changed;
    }

    public string Name { get; }

    /// <summary>Replaces the user's file with the built-in one (the parameter is <see cref="Name"/>).</summary>
    public IAsyncRelayCommand<string?> UpdateCommand { get; }

    [ObservableProperty]
    private bool _isChecked;

    [ObservableProperty]
    private bool _isSuggested;

    [ObservableProperty]
    private bool _updateAvailable;

    partial void OnIsCheckedChanged(bool value) => _changed();
}

/// <summary>A project folder of the selected profile with its "Open .vtignore" command (the parameter is <see cref="Folder"/>).</summary>
public sealed record ProjectFolderRow(string Folder, IAsyncRelayCommand<string?> OpenCommand);

/// <summary>
/// Edits the presets and extra exclusions of the profile selected in the folder panel and shows the effective result.
/// UI thread only. Profiles are saved through <see cref="FolderProfileViewModel"/>, never directly.
/// </summary>
public sealed partial class ExclusionSettingsViewModel : ObservableObject
{
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);

    private readonly FolderProfileViewModel _folders;
    private readonly IEffectiveExclusions _effective;
    private readonly IPresetStore _presets;
    private readonly IDialogService _dialogs;
    private readonly IVtIgnoreFiles _vtIgnore;
    private readonly IFileShellService _shell;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly ILogger<ExclusionSettingsViewModel> _logger;

    private string? _loadedProfile;
    private bool _loading;
    private CancellationTokenSource? _typing;
    private Task _pending = Task.CompletedTask;

    public ExclusionSettingsViewModel(
        FolderProfileViewModel folders,
        IEffectiveExclusions effective,
        IPresetStore presets,
        IDialogService dialogs,
        IVtIgnoreFiles vtIgnore,
        IFileShellService shell,
        ILogger<ExclusionSettingsViewModel> logger,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _folders = folders;
        _effective = effective;
        _presets = presets;
        _dialogs = dialogs;
        _vtIgnore = vtIgnore;
        _shell = shell;
        _logger = logger;
        _delay = delay ?? Task.Delay;

        _folders.PropertyChanged += OnFoldersChanged;
        _folders.ProfilesChanged += (_, _) => RefreshTestSolution();
        _folders.SelectedFolders.CollectionChanged += (_, _) => RefreshProjectFolders();
        _pending = Load(_folders.SelectedProfile);
    }

    public ObservableCollection<PresetRowViewModel> Presets { get; } = new();

    /// <summary>The preview rows that match <see cref="PreviewFilter"/>; the grid sorts them by column header.</summary>
    public ObservableCollection<PreviewRow> Preview { get; } = new();

    private List<PreviewRow> _previewRows = new();

    public ObservableCollection<string> Warnings { get; } = new();

    /// <summary>The selected profile's project folders, one <c>.vtignore</c> row each.</summary>
    public ObservableCollection<ProjectFolderRow> ProjectFolders { get; } = new();

    public string? ProfileName => _loadedProfile;

    public bool HasProfile => _loadedProfile is not null;

    [ObservableProperty]
    private string _filesText = string.Empty;

    [ObservableProperty]
    private string _foldersText = string.Empty;

    /// <summary>One file-name pattern per line; empty = every file is exported.</summary>
    [ObservableProperty]
    private string _includedFilesText = string.Empty;

    /// <summary>"All files" or "Only: *.cs, *.md", from the include text as edited.</summary>
    [ObservableProperty]
    private string _includeSummary = IncludeSummaryAll;

    private const string IncludeSummaryAll = "All files";

    /// <summary>The profile's stored test solution, or null. Read-only here: only <see cref="ClearTestSolutionCommand"/> changes it.</summary>
    public string? TestSolution => _loadedProfile is not null && _folders.AllProfiles.TryGetValue(_loadedProfile, out var config)
        && !string.IsNullOrWhiteSpace(config.TestSolution)
        ? config.TestSolution
        : null;

    /// <summary>The stored test solution or "(none)".</summary>
    public string TestSolutionDisplay => TestSolution ?? "(none)";

    /// <summary>Refreshes only the test solution row; pending exclusion edits stay pending.</summary>
    private void RefreshTestSolution()
    {
        OnPropertyChanged(nameof(TestSolution));
        OnPropertyChanged(nameof(TestSolutionDisplay));
        ClearTestSolutionCommand.NotifyCanExecuteChanged();
    }

    private bool CanClearTestSolution() => TestSolution is not null;

    /// <summary>Forgets the stored test solution at once (not part of Save/Revert).</summary>
    [RelayCommand(CanExecute = nameof(CanClearTestSolution))]
    private async Task ClearTestSolutionAsync()
    {
        var profile = _loadedProfile;
        if (profile is not null && await _folders.UpdateTestSolutionAsync(profile, null))
        {
            RefreshTestSolution();
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RevertCommand))]
    private bool _isDirty;

    /// <summary>Case-insensitive text that must appear in the pattern, kind or source of a preview row.</summary>
    [ObservableProperty]
    private string _previewFilter = string.Empty;

    /// <summary>"12 entries" or "3 of 12 entries" when a filter hides rows.</summary>
    [ObservableProperty]
    private string _previewSummary = string.Empty;

    partial void OnPreviewFilterChanged(string value) => ApplyPreviewFilter();

    partial void OnFilesTextChanged(string value) => OnTextEdited();

    partial void OnFoldersTextChanged(string value) => OnTextEdited();

    partial void OnIncludedFilesTextChanged(string value) => OnTextEdited();

    /// <summary>Test hook: completes when the last profile switch or preview recalculation is done.</summary>
    internal Task WhenIdleAsync() => _pending;

    private void OnFoldersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FolderProfileViewModel.SelectedProfile))
        {
            var next = _folders.SelectedProfile;
            _pending = ChainAsync(_pending, next);
        }
    }

    // Runs on the caller's context (the UI thread): the collections below are not thread-safe.
    private async Task ChainAsync(Task previous, string? next)
    {
        try
        {
            await previous;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Previous exclusion settings task failed");
        }

        await SwitchAsync(next);
    }

    // The combo change cannot be vetoed here, so the question is asked after the switch.
    private async Task SwitchAsync(string? next)
    {
        try
        {
            var old = _loadedProfile;
            if (old is not null && old != next && IsDirty && _folders.AllProfiles.ContainsKey(old)
                && await _dialogs.ConfirmAsync("Unsaved Changes", $"Save changes to '{old}'?"))
            {
                await SaveCoreAsync(old);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not handle unsaved exclusion settings");
        }

        await Load(next);
    }

    private Task Load(string? profile)
    {
        _typing?.Cancel();
        _loading = true;
        try
        {
            _loadedProfile = profile;
            Presets.Clear();
            if (profile is null || !_folders.AllProfiles.TryGetValue(profile, out var config))
            {
                _loadedProfile = null;
                FilesText = string.Empty;
                FoldersText = string.Empty;
                IncludedFilesText = string.Empty;
            }
            else
            {
                FillPresets(config);
                FilesText = string.Join(Environment.NewLine, config.ExcludedFiles);
                FoldersText = string.Join(Environment.NewLine, config.ExcludedFolders);
                IncludedFilesText = string.Join(Environment.NewLine, config.IncludedFiles);
            }
        }
        finally
        {
            _loading = false;
        }

        OnPropertyChanged(nameof(ProfileName));
        OnPropertyChanged(nameof(HasProfile));
        RefreshTestSolution();
        RefreshProjectFolders();
        RecalculatePreview();
        RecomputeDirty();
        return Task.CompletedTask;
    }

    private IReadOnlyList<string> SuggestedPresets(IEnumerable<string> names)
    {
        var loaded = new List<ExclusionPreset>();
        foreach (var name in names)
        {
            var preset = _presets.TryLoad(name, out _);
            if (preset is not null)
            {
                loaded.Add(preset);
            }
        }

        return PresetDetector.Suggest(_folders.SelectedFolders, loaded);
    }

    /// <summary>Folders were added, edited or removed in the Main tab: refresh the rows and the suggestions.</summary>
    private void RefreshProjectFolders()
    {
        ProjectFolders.Clear();
        if (_loadedProfile is null)
        {
            return;
        }

        foreach (var folder in _folders.SelectedFolders)
        {
            ProjectFolders.Add(new ProjectFolderRow(folder, OpenVtIgnoreCommand));
        }

        var suggested = SuggestedPresets(Presets.Select(p => p.Name));
        foreach (var row in Presets)
        {
            row.IsSuggested = suggested.Contains(row.Name, StringComparer.OrdinalIgnoreCase);
        }
    }

    private void FillPresets(VectorStoreConfig config)
    {
        var names = _presets.Names().ToList();
        var suggested = SuggestedPresets(names);
        var updates = _presets.UpdatesAvailable();

        // A preset the profile lists but the folder lacks stays visible, so it can be unticked.
        foreach (var missing in config.Presets.Where(p => !names.Contains(p, StringComparer.OrdinalIgnoreCase)))
        {
            names.Add(missing);
        }

        foreach (var name in names)
        {
            Presets.Add(new PresetRowViewModel(
                name,
                config.Presets.Contains(name, StringComparer.OrdinalIgnoreCase),
                suggested.Contains(name, StringComparer.OrdinalIgnoreCase),
                updates.Contains(name, StringComparer.OrdinalIgnoreCase),
                UpdatePresetCommand,
                OnPresetToggled));
        }
    }

    private void OnPresetToggled()
    {
        if (_loading)
        {
            return;
        }

        RecalculatePreview();
        RecomputeDirty();
    }

    private void OnTextEdited()
    {
        if (_loading)
        {
            return;
        }

        RecomputeDirty();
        _typing?.Cancel();
        _typing?.Dispose();
        var cts = _typing = new CancellationTokenSource();
        _pending = DebouncedPreviewAsync(cts.Token);
    }

    private async Task DebouncedPreviewAsync(CancellationToken token)
    {
        try
        {
            await _delay(TypingPause, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!token.IsCancellationRequested)
        {
            RecalculatePreview();
        }
    }

    private static List<string> Lines(string text) =>
        text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(ExclusionPatterns.Normalize)
            .OfType<string>()
            .ToList();

    private VectorStoreConfig EditCopy() => new()
    {
        Presets = Presets.Where(p => p.IsChecked).Select(p => p.Name).ToList(),
        ExcludedFiles = Lines(FilesText),
        ExcludedFolders = Lines(FoldersText),
        IncludedFiles = Lines(IncludedFilesText),
    };

    private void ApplyPreviewFilter()
    {
        Preview.Clear();
        foreach (var row in ExclusionPreviewBuilder.Filter(_previewRows, PreviewFilter))
        {
            Preview.Add(row);
        }

        PreviewSummary = ExclusionPreviewBuilder.Summary(Preview.Count, _previewRows.Count);
    }

    private void RecalculatePreview()
    {
        _previewRows = new List<PreviewRow>();
        Warnings.Clear();
        if (_loadedProfile is null)
        {
            ApplyPreviewFilter();
            return;
        }

        var edit = EditCopy();
        IncludeSummary = edit.IncludedFiles.Count == 0 ? IncludeSummaryAll : "Only: " + string.Join(", ", edit.IncludedFiles);
        var set = _effective.Resolve(edit);
        _previewRows = ExclusionPreviewBuilder.Build(set, edit);
        foreach (var warning in set.Warnings)
        {
            Warnings.Add(warning);
        }

        ApplyPreviewFilter();
    }

    private void RecomputeDirty()
    {
        if (_loadedProfile is null || !_folders.AllProfiles.TryGetValue(_loadedProfile, out var saved))
        {
            IsDirty = false;
            return;
        }

        var edit = EditCopy();
        IsDirty = !edit.Presets.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(saved.Presets)
            || !edit.ExcludedFiles.SequenceEqual(saved.ExcludedFiles)
            || !edit.ExcludedFolders.SequenceEqual(saved.ExcludedFolders)
            || !edit.IncludedFiles.SequenceEqual(saved.IncludedFiles);
    }

    private bool CanSaveOrRevert() => IsDirty && HasProfile;

    [RelayCommand(CanExecute = nameof(CanSaveOrRevert))]
    private async Task SaveAsync()
    {
        var profile = _loadedProfile;
        if (profile is not null && await SaveCoreAsync(profile))
        {
            await Load(profile);
        }
    }

    /// <summary>Saves the edit copy to <paramref name="profile"/>; extras already covered by a higher layer are dropped.</summary>
    private Task<bool> SaveCoreAsync(string profile)
    {
        var edit = EditCopy();
        var set = _effective.Resolve(edit);

        // Keep the profile's own order for presets it already had, then the newly ticked ones.
        var had = _folders.AllProfiles.TryGetValue(profile, out var saved) ? saved.Presets : new List<string>();
        var presets = had.Where(p => edit.Presets.Contains(p, StringComparer.OrdinalIgnoreCase))
            .Concat(edit.Presets.Where(p => !had.Contains(p, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        return _folders.UpdateExclusionsAsync(
            profile,
            presets,
            set.Files.Where(e => e.Layer == ExclusionLayer.Profile).Select(e => e.Pattern).ToList(),
            set.Folders.Where(e => e.Layer == ExclusionLayer.Profile).Select(e => e.Pattern).ToList(),
            edit.IncludedFiles);
    }

    [RelayCommand(CanExecute = nameof(CanSaveOrRevert))]
    private Task RevertAsync() => Load(_loadedProfile);

    [RelayCommand]
    private async Task OpenVtIgnoreAsync(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        try
        {
            if (!_vtIgnore.Exists(folder))
            {
                if (!await _dialogs.ConfirmAsync("Create .vtignore", $"Create .vtignore in {folder}?"))
                {
                    return;
                }

                _vtIgnore.Create(folder);
            }

            _shell.OpenFile(_vtIgnore.PathFor(folder));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not open or create .vtignore in {Folder}", folder);
            await _dialogs.ShowMessageAsync("Error", $"Could not open .vtignore: {ex.Message}", MessageType.Error);
        }
    }

    [RelayCommand]
    private async Task UpdatePresetAsync(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        try
        {
            _presets.Update(name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not update preset {Preset}", name);
            await _dialogs.ShowMessageAsync("Error", $"Could not update preset '{name}': {ex.Message}", MessageType.Error);
            return;
        }

        var updates = _presets.UpdatesAvailable();
        foreach (var row in Presets)
        {
            row.UpdateAvailable = updates.Contains(row.Name, StringComparer.OrdinalIgnoreCase);
        }

        RecalculatePreview();
    }
}
