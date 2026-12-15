using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels;

/// <summary>
/// Plain-C# <see cref="IUserInterface"/> that updates <see cref="ShellState"/>.
/// Does not write <see cref="ShellState.IsBusy"/> (ActionRunner owns it). Never touches a dispatcher: the caller (Studio's decorator) marshals to the UI thread first.
/// </summary>
public sealed class ShellUiSink : IUserInterface
{
    private readonly ShellState _state;
    private readonly IDialogService _dialogs;
    private readonly ILogger<ShellUiSink> _logger;

    public ShellUiSink(ShellState state, IDialogService dialogs, ILogger<ShellUiSink> logger)
    {
        _state = state;
        _dialogs = dialogs;
        _logger = logger;
    }

    public int TotalWork { get; set; }

    public void WorkStart(string workText, IEnumerable<string> selectedFolders)
    {
        TotalWork = GetTotalFolders(selectedFolders?.ToList());
        _state.StatusText = workText;
        _state.ProgressMaximum = Math.Max(1, TotalWork);
        _state.ProgressValue = 0;
    }

    public void UpdateProgress(int current) => _state.ProgressValue = current;

    public void UpdateStatus(string statusText) => _state.StatusText = statusText;

    public void WorkFinish()
    {
        _state.ProgressValue = 0;
        _state.StatusText = "Finished";
    }

    public void ShowMessage(string message, string title = "Information", MessageType type = MessageType.Information)
    {
        _ = ShowAsync(message, title, type);
    }

    private async Task ShowAsync(string message, string title, MessageType type)
    {
        try
        {
            await _dialogs.ShowMessageAsync(title, message, type).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Showing message '{Title}' failed", title);
        }
    }

    // Same counting as OaiUI/WinFormsUserInterface.GetTotalFolders: each folder + its subfolders.
    private static int GetTotalFolders(List<string>? selectedFolders)
    {
        if (selectedFolders == null || selectedFolders.Count == 0) return 1;
        var total = 0;
        foreach (var folder in selectedFolders)
        {
            try
            {
                total += 1 + Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).Length;
            }
            catch
            {
                total += 1;
            }
        }
        return Math.Max(1, total);
    }
}
