using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IHandlerFactory _handlers;
    private readonly IOutputPathSuggester _paths;
    private readonly IAppShell _shell;
    private readonly ILogger<MainWindowViewModel> _logger;

    public MainWindowViewModel(
        FolderProfileViewModel folders,
        ShellState shellState,
        IDialogService dialogs,
        IHandlerFactory handlers,
        IOutputPathSuggester paths,
        IAppShell shell,
        ILogger<MainWindowViewModel> logger)
    {
        Folders = folders;
        ShellState = shellState;
        _dialogs = dialogs;
        _handlers = handlers;
        _paths = paths;
        _shell = shell;
        _logger = logger;

        ShellState.PropertyChanged += OnShellStateChanged;
        Folders.PropertyChanged += OnFoldersChanged;
    }

    public FolderProfileViewModel Folders { get; }

    public ShellState ShellState { get; }

    public string WindowTitle =>
        string.IsNullOrEmpty(Folders.SelectedProfile)
            ? $"VecTool v{_shell.VersionText}"
            : $"VecTool v{_shell.VersionText} - {Folders.SelectedProfile}";

    private bool CanRunAction() => !ShellState.IsBusy;

    private void OnShellStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellState.IsBusy))
        {
            ConvertToMarkdownCommand.NotifyCanExecuteChanged();
            GetGitChangesCommand.NotifyCanExecuteChanged();
            FileSizeSummaryCommand.NotifyCanExecuteChanged();
        }
    }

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

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task GetGitChangesAsync() => ShowComingLaterAsync("Get Git Changes");

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task FileSizeSummaryAsync() => ShowComingLaterAsync("File Size Summary");

    private Task ShowComingLaterAsync(string title) =>
        _dialogs.ShowMessageAsync(title, "This action comes in a later slice.", MessageType.Information);

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private async Task ConvertToMarkdownAsync()
    {
        using Props p = _logger.SetContext().Add("CommandName", "ConvertToMarkdown");

        if (!Folders.HasFolders)
        {
            await _dialogs.ShowMessageAsync("No Folders Selected", "Please select one or more folders first.", MessageType.Warning);
            return;
        }

        try
        {
            var config = Folders.CurrentConfig;
            var profile = Folders.SelectedProfile ?? "default";
            var suggested = await _paths.SuggestAsync(profile, config, RecentFileType.Codebase_Md);

            var outputPath = await _dialogs.PickSaveFileAsync(
                "Save as Markdown...",
                suggested,
                new[]
                {
                    new FileFilter("Markdown files", new[] { "*.md" }),
                    new FileFilter("All files", new[] { "*.*" }),
                });
            if (outputPath is null)
            {
                return;
            }

            ShellState.IsBusy = true;
            var exporter = _handlers.CreateMarkdownExporter();
            await exporter.ExportAsync(outputPath, config);
            await _dialogs.ShowMessageAsync("Success", $"Successfully generated file at:\n{outputPath}", MessageType.Information);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Convert to Markdown failed");
            await _dialogs.ShowMessageAsync("Error", $"An error occurred: {ex.Message}", MessageType.Error);
        }
        finally
        {
            ShellState.IsBusy = false;
        }
    }
}
