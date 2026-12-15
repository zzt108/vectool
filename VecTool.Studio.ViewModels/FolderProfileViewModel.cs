using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

/// <summary>Folder profile ("vector store") selection, creation and its folder list.</summary>
public sealed partial class FolderProfileViewModel : ObservableObject
{
    private readonly IProfileStore _store;
    private readonly ILastSelectionService _lastSelection;
    private readonly IDialogService _dialogs;
    private readonly ILogger<FolderProfileViewModel> _logger;

    private Dictionary<string, VectorStoreConfig> _all = new();
    private bool _loading;

    public FolderProfileViewModel(
        IProfileStore store,
        ILastSelectionService lastSelection,
        IDialogService dialogs,
        ILogger<FolderProfileViewModel> logger)
    {
        _store = store;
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

    public bool HasFolders => SelectedFolders.Count > 0;

    /// <summary>The selected profile's config, else a default one.</summary>
    public VectorStoreConfig CurrentConfig =>
        SelectedProfile is not null && _all.TryGetValue(SelectedProfile, out var cfg)
            ? cfg
            : _store.CreateDefault();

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
        ApplySelection(value, remember: !_loading);
    }

    private void ApplySelection(string? name, bool remember)
    {
        SelectedFolders.Clear();
        if (name is null || !_all.TryGetValue(name, out var cfg))
        {
            return;
        }

        foreach (var folder in cfg.FolderPaths ?? new List<string>())
        {
            SelectedFolders.Add(folder);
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

        try
        {
            _store.SaveAll(_all);
        }
        catch (Exception ex)
        {
            _all.Remove(name);
            _logger.LogError(ex, "Saving new vector store '{Name}' failed", name);
            await _dialogs.ShowMessageAsync("Error", $"Could not save the new vector store: {ex.Message}", MessageType.Error);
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
        try
        {
            _store.SaveAll(_all);
        }
        catch (Exception ex)
        {
            _all[name] = config;
            _logger.LogError(ex, "Removing vector store '{Name}' failed", name);
            await _dialogs.ShowMessageAsync("Error", $"Could not remove the vector store: {ex.Message}", MessageType.Error);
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

        try
        {
            _store.SaveAll(_all);
        }
        catch (Exception ex)
        {
            config.FolderPaths.Remove(folder);
            SelectedFolders.Remove(folder);
            _logger.LogError(ex, "Saving folder '{Folder}' failed", folder);
            await _dialogs.ShowMessageAsync("Error", $"Could not save the folder: {ex.Message}", MessageType.Error);
        }
    }
}
