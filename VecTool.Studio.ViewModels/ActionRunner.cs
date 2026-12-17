using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

/// <summary>
/// The shared frame of every menu action: folder guard, busy flag, log scope, body, error message.
/// The single writer of <see cref="ShellState.IsBusy"/>.
/// </summary>
public sealed class ActionRunner
{
    private readonly FolderProfileViewModel _folders;
    private readonly ShellState _state;
    private readonly IDialogService _dialogs;
    private readonly ILogger<ActionRunner> _logger;

    public ActionRunner(FolderProfileViewModel folders, ShellState state, IDialogService dialogs, ILogger<ActionRunner> logger)
    {
        _folders = folders;
        _state = state;
        _dialogs = dialogs;
        _logger = logger;
    }

    public async Task RunAsync(
        string commandName,
        bool requireFolders,
        Func<Task> body,
        string errorTitle = "Error",
        string errorPrefix = "An error occurred: ")
    {
        using Props p = _logger.SetContext().Add("CommandName", commandName);

        if (requireFolders && !_folders.HasFolders)
        {
            await _dialogs.ShowMessageAsync("No Folders Selected", "Please select one or more folders first.", MessageType.Warning);
            return;
        }

        _state.IsBusy = true;
        _folders.ClearResolveWarnings();
        try
        {
            await body();
            ReportExclusionWarnings();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Command} failed", commandName);
            await _dialogs.ShowMessageAsync(errorTitle, errorPrefix + ex.Message, MessageType.Error);
        }
        finally
        {
            _state.IsBusy = false;
        }
    }

    /// <summary>A missing or broken preset in the resolve the export used means it excluded less: say so in the status line (no dialog).</summary>
    private void ReportExclusionWarnings()
    {
        if (!_folders.HasFolders)
        {
            return;
        }

        var warnings = _folders.LastResolveWarnings;
        if (warnings.Count > 0)
        {
            _logger.LogWarning("Exported with exclusion warnings: {Warnings}", string.Join(" ", warnings));
            _state.StatusText = "Exclusion warnings: " + string.Join(" ", warnings);
        }
    }
}
