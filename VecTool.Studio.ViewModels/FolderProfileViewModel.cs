using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

/// <summary>Folder profile ("vector store") selection, creation and its folder list.</summary>
public sealed partial class FolderProfileViewModel : ObservableObject
{
    private readonly IProfileStore _store;
    private readonly IEffectiveExclusions _effective;
    private readonly ILastSelectionService _lastSelection;
    private readonly IDialogService _dialogs;
    private readonly ILogger<FolderProfileViewModel> _logger;

    private Dictionary<string, VectorStoreConfig> _all = new();
    private bool _loading;

    public FolderProfileViewModel(
        IProfileStore store,
        IEffectiveExclusions effective,
        ILastSelectionService lastSelection,
        IDialogService dialogs,
        ILogger<FolderProfileViewModel> logger)
    {
        _store = store;
        _effective = effective;
        _lastSelection = lastSelection;
        _dialogs = dialogs;
        _logger = logger;
        SelectedFolders.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasFolders));
        Load();
    }

    public ObservableCollection<string> Profiles { get; } = new();

    public ObservableCollection<string> SelectedFolders { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveProfileCommand))]
    private string? _selectedProfile;

    [ObservableProperty]
    private string _newProfileName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditFolderCommand), nameof(RemoveFolderCommand))]
    private string? _selectedFolder;

    public bool HasFolders => SelectedFolders.Count > 0;

    /// <summary>Watched folders of the selected profile.</summary>
    public ObservableCollection<string> WatchedFolders { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveWatchedFolderCommand), nameof(EditWatchedFolderCommand))]
    private string? _selectedWatchedFolder;

    /// <summary>All profiles by name. UI thread only.</summary>
    public IReadOnlyDictionary<string, VectorStoreConfig> AllProfiles => _all;

    /// <summary>Raised after every successful save.</summary>
    public event EventHandler? ProfilesChanged;

    /// <summary>
    /// The selected profile's raw config (its own extras only), else a default one. For folder paths and editing only:
    /// exports use <see cref="EffectiveConfig"/> (a source-scan test guards <c>ActionsViewModel</c> and <c>ActionRunner</c>).
    /// </summary>
    public VectorStoreConfig CurrentConfig =>
        SelectedProfile is not null && _all.TryGetValue(SelectedProfile, out var cfg)
            ? cfg
            : _store.CreateDefault();

    /// <summary>The selected profile's config with global, preset and extra exclusions merged: what every export uses.</summary>
    public VectorStoreConfig EffectiveConfig
    {
        get
        {
            var profile = CurrentConfig;
            var set = _effective.Resolve(profile);
            LastResolveWarnings = set.Warnings;
            return _effective.ApplyTo(profile, set);
        }
    }

    /// <summary>
    /// Warnings (missing or broken presets) of the resolve behind the most recent <see cref="EffectiveConfig"/> read,
    /// so an export reports what it actually used. Reset with <see cref="ClearResolveWarnings"/> before an action.
    /// </summary>
    public IReadOnlyList<string> LastResolveWarnings { get; private set; } = [];

    public void ClearResolveWarnings() => LastResolveWarnings = [];

    /// <summary>Effective excluded folder patterns (global, presets, extras) of all profiles together.</summary>
    public IReadOnlyList<string> EffectiveExcludedFoldersOfAllProfiles() =>
        _all.Values
            .SelectMany(c => _effective.Resolve(c).Folders.Select(e => e.Pattern))
            .ToList();

    /// <summary>
    /// Replaces the exclusion settings of a profile and saves; on failure the old values come back.
    /// </summary>
    public async Task<bool> UpdateExclusionsAsync(
        string profile,
        IReadOnlyList<string> presets,
        IReadOnlyList<string> files,
        IReadOnlyList<string> folders,
        IReadOnlyList<string>? includedFiles = null)
    {
        if (!_all.TryGetValue(profile, out var config))
        {
            return false;
        }

        var (oldPresets, oldFiles, oldFolders, oldIncluded) =
            (config.Presets, config.ExcludedFiles, config.ExcludedFolders, config.IncludedFiles);
        config.Presets = presets.ToList();
        config.ExcludedFiles = files.ToList();
        config.ExcludedFolders = folders.ToList();
        if (includedFiles is not null)
        {
            config.IncludedFiles = includedFiles.ToList();
        }

        var saved = await TrySaveAsync(
            () =>
            {
                config.Presets = oldPresets;
                config.ExcludedFiles = oldFiles;
                config.ExcludedFolders = oldFolders;
                config.IncludedFiles = oldIncluded;
            },
            "Could not save the exclusion settings");
        if (saved)
        {
            OnPropertyChanged(nameof(CurrentConfig));
            OnPropertyChanged(nameof(EffectiveConfig));
        }

        return saved;
    }

    /// <summary>
    /// Stores (or clears, with null) the solution Run Tests uses for a profile and saves; on failure the old value comes back.
    /// Returns false for a profile that no longer exists.
    /// </summary>
    public async Task<bool> UpdateTestSolutionAsync(string profile, string? path)
    {
        if (!_all.TryGetValue(profile, out var config))
        {
            return false;
        }

        var old = config.TestSolution;
        config.TestSolution = path;

        var saved = await TrySaveAsync(() => config.TestSolution = old, "Could not save the test solution");
        if (saved)
        {
            OnPropertyChanged(nameof(CurrentConfig));
            OnPropertyChanged(nameof(EffectiveConfig));
        }

        return saved;
    }

    private void Load()
    {
        _all = _store.LoadAll();
        Profiles.Clear();
        foreach (var name in _all.Keys)
        {
            Profiles.Add(name);
        }

        var last = _lastSelection.GetLastSelectedVectorStore();
        var initial = last is not null && _all.ContainsKey(last) ? last : Profiles.FirstOrDefault();

        _loading = true;
        try
        {
            if (initial is not null)
            {
                SelectedProfile = initial;
            }
            ApplySelection(SelectedProfile, remember: false);
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnSelectedProfileChanged(string? value)
    {
        OnPropertyChanged(nameof(CurrentConfig));
        OnPropertyChanged(nameof(EffectiveConfig));
        ApplySelection(value, remember: !_loading);
    }

    private void ApplySelection(string? name, bool remember)
    {
        SelectedFolders.Clear();
        WatchedFolders.Clear();
        SelectedFolder = null;
        SelectedWatchedFolder = null;
        if (name is null || !_all.TryGetValue(name, out var cfg))
        {
            return;
        }

        foreach (var folder in cfg.FolderPaths ?? new List<string>())
        {
            SelectedFolders.Add(folder);
        }

        foreach (var folder in cfg.WatchedFolders)
        {
            WatchedFolders.Add(folder);
        }

        if (remember)
        {
            _lastSelection.SetLastSelectedVectorStore(name);
        }
    }

    [RelayCommand]
    private async Task CreateProfileAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "CreateProfile");

        var name = NewProfileName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            await _dialogs.ShowMessageAsync("Input Required", "Please enter a name for the new vector store.", MessageType.Warning);
            return;
        }

        if (_all.ContainsKey(name))
        {
            await _dialogs.ShowMessageAsync("Duplicate Name", $"A vector store named '{name}' already exists.", MessageType.Warning);
            return;
        }

        var config = _store.CreateDefault();
        config.FolderPaths = new List<string>();
        _all[name] = config;

        if (!await TrySaveAsync(() => _all.Remove(name), "Could not save the new vector store"))
        {
            return;
        }

        Profiles.Add(name);
        SelectedProfile = name;
        NewProfileName = string.Empty;
        await _dialogs.ShowMessageAsync("Success", $"Vector store '{name}' created.", MessageType.Information);
    }

    private bool HasSelectedProfile() => SelectedProfile is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedProfile))]
    private async Task RemoveProfileAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "RemoveProfile");

        var name = SelectedProfile;
        if (name is null || !_all.TryGetValue(name, out var config))
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Remove Vector Store",
            $"Remove the vector store '{name}'? Its folder list is deleted; the folders themselves are not touched.");
        if (!confirmed)
        {
            return;
        }

        _all.Remove(name);
        if (!await TrySaveAsync(() => _all[name] = config, "Could not remove the vector store"))
        {
            return;
        }

        var index = Profiles.IndexOf(name);
        Profiles.Remove(name);
        SelectedProfile = Profiles.Count == 0 ? null : Profiles[Math.Min(index, Profiles.Count - 1)];
    }

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "AddFolder");

        if (SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            await _dialogs.ShowMessageAsync("No Vector Store", "Please select or create a vector store first.", MessageType.Warning);
            return;
        }

        var folder = await _dialogs.PickFolderAsync("Select a folder to add", null);
        if (folder is null)
        {
            return;
        }

        if (SelectedFolders.Contains(folder, StringComparer.Ordinal))
        {
            return;
        }

        config.FolderPaths ??= new List<string>();
        config.FolderPaths.Add(folder);
        SelectedFolders.Add(folder);

        await TrySaveAsync(
            () =>
            {
                config.FolderPaths.Remove(folder);
                SelectedFolders.Remove(folder);
            },
            "Could not save the folder");
    }

    [RelayCommand]
    private async Task AddWatchedFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "AddWatchedFolder");

        if (SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            await _dialogs.ShowMessageAsync("No Vector Store", "Please select or create a vector store first.", MessageType.Warning);
            return;
        }

        var folder = PathUtil.TryNormalize(await _dialogs.PickFolderAsync("Select a folder to watch", null));
        if (folder is null
            || config.WatchedFolders.Any(existing => folder.Equals(PathUtil.TryNormalize(existing), StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        // Stored and shown as %APPDATA%\... where possible; readers expand it through PathUtil.TryNormalize.
        var stored = PathUtil.ContractKnownFolders(folder);
        config.WatchedFolders.Add(stored);
        WatchedFolders.Add(stored);

        await TrySaveAsync(
            () =>
            {
                config.WatchedFolders.Remove(stored);
                WatchedFolders.Remove(stored);
            },
            "Could not save the watched folder");
    }

    private bool HasSelectedWatchedFolder() => SelectedWatchedFolder is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedWatchedFolder))]
    private async Task RemoveWatchedFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "RemoveWatchedFolder");

        var folder = SelectedWatchedFolder;
        if (folder is null || SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            return;
        }

        var index = config.WatchedFolders.IndexOf(folder);
        if (index < 0)
        {
            return;
        }

        config.WatchedFolders.RemoveAt(index);
        WatchedFolders.RemoveAt(index);
        SelectedWatchedFolder = null;

        await TrySaveAsync(
            () =>
            {
                config.WatchedFolders.Insert(index, folder);
                WatchedFolders.Insert(index, folder);
                SelectedWatchedFolder = folder;
            },
            "Could not remove the watched folder");
    }

    /// <summary>
    /// Replaces the entry at <paramref name="index"/> in the config list and the shown list, selects the new value and saves.
    /// On failure the old value goes back to the same index and is selected again.
    /// </summary>
    private async Task ReplaceAtAsync(
        List<string> configList,
        ObservableCollection<string> shown,
        int index,
        string newValue,
        Action<string?> select,
        string failure)
    {
        var old = configList[index];
        configList[index] = newValue;
        shown[index] = newValue;
        select(newValue);

        await TrySaveAsync(
            () =>
            {
                configList[index] = old;
                shown[index] = old;
                select(old);
            },
            failure);
    }

    private bool HasSelectedFolder() => SelectedFolder is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedFolder))]
    private async Task EditFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "EditFolder");

        var old = SelectedFolder;
        if (old is null || SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            return;
        }

        var index = config.FolderPaths?.IndexOf(old) ?? -1;
        if (index < 0)
        {
            return;
        }

        var picked = await _dialogs.PickFolderAsync($"Select a folder to replace '{old}'", old);
        if (picked is null
            || picked.Equals(old, StringComparison.Ordinal)
            || SelectedFolders.Contains(picked, StringComparer.Ordinal))
        {
            return;
        }

        await ReplaceAtAsync(config.FolderPaths!, SelectedFolders, index, picked, f => SelectedFolder = f, "Could not save the folder");
    }

    [RelayCommand(CanExecute = nameof(HasSelectedFolder))]
    private async Task RemoveFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "RemoveFolder");

        var folder = SelectedFolder;
        if (folder is null || SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            return;
        }

        var index = config.FolderPaths?.IndexOf(folder) ?? -1;
        if (index < 0)
        {
            return;
        }

        config.FolderPaths!.RemoveAt(index);
        SelectedFolders.RemoveAt(index);
        SelectedFolder = null;

        await TrySaveAsync(
            () =>
            {
                config.FolderPaths.Insert(index, folder);
                SelectedFolders.Insert(index, folder);
                SelectedFolder = folder;
            },
            "Could not remove the folder");
    }

    [RelayCommand(CanExecute = nameof(HasSelectedWatchedFolder))]
    private async Task EditWatchedFolderAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "EditWatchedFolder");

        var old = SelectedWatchedFolder;
        if (old is null || SelectedProfile is null || !_all.TryGetValue(SelectedProfile, out var config))
        {
            return;
        }

        var index = config.WatchedFolders.IndexOf(old);
        if (index < 0)
        {
            return;
        }

        var picked = PathUtil.TryNormalize(
            await _dialogs.PickFolderAsync($"Select a folder to replace '{old}'", PathUtil.TryNormalize(old)));
        if (picked is null)
        {
            return;
        }

        // Matches any entry, the edited one included: same folder (also via the variable form) or a duplicate of another entry.
        if (config.WatchedFolders.Any(existing => picked.Equals(PathUtil.TryNormalize(existing), StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var stored = PathUtil.ContractKnownFolders(picked);
        await ReplaceAtAsync(config.WatchedFolders, WatchedFolders, index, stored, f => SelectedWatchedFolder = f, "Could not save the watched folder");
    }

    /// <summary>Saves all profiles; on failure rolls the change back and shows the error.</summary>
    private async Task<bool> TrySaveAsync(Action rollback, string failure)
    {
        try
        {
            _store.SaveAll(_all);
        }
        catch (Exception ex)
        {
            rollback();
            _logger.LogError(ex, "{Failure}", failure);
            await _dialogs.ShowMessageAsync("Error", $"{failure}: {ex.Message}", MessageType.Error);
            return false;
        }

        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
