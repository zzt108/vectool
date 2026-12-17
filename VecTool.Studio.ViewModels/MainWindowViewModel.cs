using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Settings;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IAppShell _shell;
    private readonly ILogger<MainWindowViewModel> _logger;

    public MainWindowViewModel(
        FolderProfileViewModel folders,
        ShellState shellState,
        ActionsViewModel actions,
        RecentFilesViewModel recentFiles,
        ExclusionSettingsViewModel settings,
        IDialogService dialogs,
        IAppShell shell,
        ILogger<MainWindowViewModel> logger)
    {
        Folders = folders;
        ShellState = shellState;
        Actions = actions;
        RecentFiles = recentFiles;
        Settings = settings;
        _dialogs = dialogs;
        _shell = shell;
        _logger = logger;

        Folders.PropertyChanged += OnFoldersChanged;
    }

    public FolderProfileViewModel Folders { get; }

    public ShellState ShellState { get; }

    public ActionsViewModel Actions { get; }

    public RecentFilesViewModel RecentFiles { get; }

    public ExclusionSettingsViewModel Settings { get; }

    public string WindowTitle =>
        string.IsNullOrEmpty(Folders.SelectedProfile)
            ? $"VecTool v{_shell.VersionText}"
            : $"VecTool v{_shell.VersionText} - {Folders.SelectedProfile}";

    private void OnFoldersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FolderProfileViewModel.SelectedProfile))
        {
            OnPropertyChanged(nameof(WindowTitle));
        }
    }

    [RelayCommand]
    private void Exit() => _shell.Exit();

    [RelayCommand]
    private Task AboutAsync() =>
        _dialogs.ShowMessageAsync("About", $"VecTool.Studio v{_shell.VersionText}", MessageType.Information);
}
