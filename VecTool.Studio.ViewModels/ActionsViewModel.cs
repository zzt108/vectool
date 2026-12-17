using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VecTool.Configuration;
using VecTool.Core.Helpers;
using VecTool.Handlers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

/// <summary>The menu actions. Each command states what it does; <see cref="ActionRunner"/> frames it.</summary>
public sealed partial class ActionsViewModel : ObservableObject
{
    private static readonly FileFilter[] SolutionFilters =
    {
        new("Solution files", new[] { "*.sln", "*.slnx" }),
        new("All files", new[] { "*.*" }),
    };

    private static readonly FileFilter[] XmlFilters =
    {
        new("XML files", new[] { "*.xml" }),
        new("All files", new[] { "*.*" }),
    };

    private static readonly FileFilter[] MarkdownFilters =
    {
        new("Markdown files", new[] { "*.md" }),
        new("All files", new[] { "*.*" }),
    };

    private readonly ActionRunner _runner;
    private readonly FolderProfileViewModel _folders;
    private readonly ShellState _state;
    private readonly IDialogService _dialogs;
    private readonly IHandlerFactory _handlers;
    private readonly IOutputPathSuggester _paths;
    private readonly ISolutionFinder _solutions;

    public ActionsViewModel(
        ActionRunner runner,
        FolderProfileViewModel folders,
        ShellState state,
        IDialogService dialogs,
        IHandlerFactory handlers,
        IOutputPathSuggester paths,
        ISolutionFinder solutions)
    {
        _runner = runner;
        _folders = folders;
        _state = state;
        _dialogs = dialogs;
        _handlers = handlers;
        _paths = paths;
        _solutions = solutions;

        _state.PropertyChanged += OnShellStateChanged;
    }

    private bool CanRunAction() => !_state.IsBusy;

    private string ProfileName => _folders.SelectedProfile ?? "default";

    private void OnShellStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellState.IsBusy))
        {
            ConvertToMarkdownCommand.NotifyCanExecuteChanged();
            GetGitChangesCommand.NotifyCanExecuteChanged();
            FileSizeSummaryCommand.NotifyCanExecuteChanged();
            RunTestsCommand.NotifyCanExecuteChanged();
            ExportRepomixCommand.NotifyCanExecuteChanged();
            ExportRepomixLeanCommand.NotifyCanExecuteChanged();
            LlmHandoffPackCommand.NotifyCanExecuteChanged();
            LlmProjectOverviewCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task ConvertToMarkdownAsync() =>
        _runner.RunAsync("ConvertToMarkdown", requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var suggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.Codebase_Md, "");
            var outputPath = await _dialogs.PickSaveFileAsync("Save as Markdown...", suggested, MarkdownFilters);
            if (outputPath is null)
            {
                return;
            }

            await _handlers.CreateMarkdownExporter().ExportAsync(outputPath, config);
            await _dialogs.ShowMessageAsync("Success", $"Successfully generated file at:\n{outputPath}", MessageType.Information);
        });

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task GetGitChangesAsync() =>
        _runner.RunAsync("GetGitChanges", requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var gitSuggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.Git_Md, "");
            var mdSuggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.Codebase_Md, "");
            var gitPath = await _dialogs.PickSaveFileAsync("Save Git Changes As...", gitSuggested, MarkdownFilters);
            if (gitPath is null)
            {
                return;
            }

            // MD export goes next to the git file, named by the Codebase_Md suggestion.
            var mdPath = Path.Combine(Path.GetDirectoryName(gitPath)!, Path.GetFileName(mdSuggested));
            await _handlers.CreateGitChangesExporter().ExportAsync(gitPath, mdPath, config);
            await _dialogs.ShowMessageAsync(
                "Success",
                $"Successfully generated:\n- Git Changes: {gitPath}\n- MD Export: {mdPath}",
                MessageType.Information);
        });

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task FileSizeSummaryAsync() =>
        _runner.RunAsync("FileSizeSummary", requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var suggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.Summary_Md, "");
            var outputPath = await _dialogs.PickSaveFileAsync("Save File Size Summary As...", suggested, MarkdownFilters);
            if (outputPath is null)
            {
                return;
            }

            await _handlers.CreateFileSizeSummaryExporter().ExportAsync(outputPath, config);
            await _dialogs.ShowMessageAsync("Success", $"Successfully generated file at:\n{outputPath}", MessageType.Information);
        });

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task RunTestsAsync() =>
        _runner.RunAsync("RunTests", requireFolders: true, async () =>
        {
            var profile = ProfileName; // captured once: the user may switch profiles while a dialog is open
            var config = _folders.EffectiveConfig;
            var solutionPath = await ResolveTestSolutionAsync(profile, config);
            if (solutionPath is null)
            {
                return;
            }

            var branch = OutputNaming.SanitizeFileName(await _paths.GetBranchNameAsync(config)) ?? OutputNaming.UnknownBranch;
            var suggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.TestResults_Md, "");
            var outputPath = await _dialogs.PickSaveFileAsync("Save Test Results As...", suggested, MarkdownFilters);
            if (outputPath is null)
            {
                return;
            }

            // The handler reports the result itself: no success message here.
            await _handlers.CreateTestRunner(solutionPath, outputPath, branch, ProfileName, config).RunAsync(CancellationToken.None);
        }, "Test Error", "Test execution failed: ");

    /// <summary>
    /// The remembered solution if it still exists, else the single discovered one, else the user's pick
    /// (stored in the profile). Null when the user cancels.
    /// </summary>
    private async Task<string?> ResolveTestSolutionAsync(string profile, VectorStoreConfig config)
    {
        var remembered = config.TestSolution;
        if (!string.IsNullOrWhiteSpace(remembered) && _solutions.Exists(remembered))
        {
            return remembered;
        }

        var hits = _solutions.Find(config);
        if (hits.Length == 1)
        {
            return hits[0];
        }

        var start = hits.Length > 0
            ? hits[0]
            : Path.Combine(config.FolderPaths.FirstOrDefault() ?? "", "x.sln"); // the picker opens the parent of this path
        var picked = await _dialogs.PickOpenFileAsync("Select Solution File", start, SolutionFilters);
        if (picked is null)
        {
            return null;
        }

        await _folders.UpdateTestSolutionAsync(profile, picked);
        return picked;
    }

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task ExportRepomixAsync() =>
        ExportRepomixCoreAsync("ExportRepomix", new RepomixOptions(), "");

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task ExportRepomixLeanAsync() =>
        ExportRepomixCoreAsync("ExportRepomixLean", RepomixOptions.Lean, "_lean");

    private Task ExportRepomixCoreAsync(string commandName, RepomixOptions options, string suffix) =>
        _runner.RunAsync(commandName, requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var outputPath = await AskRepomixOutputPathAsync("Save Repomix Export As...", config, suffix);
            if (outputPath is null)
            {
                return;
            }

            // Repomix runs in the target directory: the first selected folder.
            var result = await _handlers.CreateRepomixExporter().ExportAsync(
                _folders.SelectedFolders[0], outputPath, config, options, CancellationToken.None);
            await ShowRepomixSuccessAsync(result, "Successfully generated Repomix export at:");
        });

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task LlmHandoffPackAsync() =>
        _runner.RunAsync("LlmHandoffPack", requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var service = _handlers.CreateHandoffPackService(_folders.SelectedFolders[0]);
            var repoRoot = await service.ResolveRepoRootAsync(_folders.SelectedFolders[0]);
            if (repoRoot is null)
            {
                return;
            }

            var docDir = Path.Combine(repoRoot, ".doc");
            var start = service.FindActiveFeatureFolder(repoRoot) ?? (Directory.Exists(docDir) ? docDir : repoRoot);
            var featureFolder = await _dialogs.PickFolderAsync("Select the feature folder for the handoff pack", start);
            if (featureFolder is null)
            {
                return;
            }

            var outputPath = await AskRepomixOutputPathAsync("Save LLM Handoff Pack As...", config, "_handoff");
            if (outputPath is null)
            {
                return;
            }

            var branch = await _paths.GetBranchNameAsync(config);
            var onBase = branch is "master" or "main";
            var result = await service.BuildAsync(repoRoot, featureFolder, outputPath, config);
            await ShowRepomixSuccessAsync(
                result,
                "Successfully generated handoff pack at:",
                onBase ? "You are on the base branch: only uncommitted and untracked files were included.\n" : null,
                "Check the pack for secrets before uploading it.");
        });

    [RelayCommand(CanExecute = nameof(CanRunAction))]
    private Task LlmProjectOverviewAsync() =>
        _runner.RunAsync("LlmProjectOverview", requireFolders: true, async () =>
        {
            var config = _folders.EffectiveConfig;
            var service = _handlers.CreateHandoffPackService(_folders.SelectedFolders[0]);
            var repoRoot = await service.ResolveRepoRootAsync(_folders.SelectedFolders[0]);
            if (repoRoot is null)
            {
                return;
            }

            var outputPath = await AskRepomixOutputPathAsync("Save LLM Project Overview As...", config, "_overview");
            if (outputPath is null)
            {
                return;
            }

            var result = await service.BuildOverviewAsync(repoRoot, outputPath, config);
            await ShowRepomixSuccessAsync(result, "Successfully generated project overview at:");
        });

    private async Task<string?> AskRepomixOutputPathAsync(string title, VectorStoreConfig config, string suffix)
    {
        var suggested = await _paths.SuggestAsync(ProfileName, config, RecentFileType.Repomix_Xml, suffix);
        return await _dialogs.PickSaveFileAsync(title, suggested, XmlFilters);
    }

    private Task ShowRepomixSuccessAsync(RepomixResult? result, string headline, string? note = null, string? footer = null)
    {
        if (result is null)
        {
            return Task.CompletedTask; // the handler already showed the reason
        }

        var tokens = result.TotalTokens is { } n ? $"~{n:N0} tokens" : "token count unknown";
        return _dialogs.ShowMessageAsync(
            "Success",
            $"{headline}\n{result.OutputPath}\n({tokens})\n{note}{footer}".TrimEnd(),
            MessageType.Information);
    }
}
