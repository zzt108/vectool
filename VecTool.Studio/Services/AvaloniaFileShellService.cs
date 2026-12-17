using System.Diagnostics;
using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Windows shell actions on a single file, clipboard through the main window.</summary>
public sealed class AvaloniaFileShellService : IFileShellService
{
    private readonly Func<TopLevel?> _topLevel;
    private readonly ILogger<AvaloniaFileShellService> _logger;

    public AvaloniaFileShellService(Func<TopLevel?> topLevel, ILogger<AvaloniaFileShellService> logger)
    {
        _topLevel = topLevel;
        _logger = logger;
    }

    public void OpenFile(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    public void OpenWith(string path)
    {
        // OpenAs_RunDLL takes the rest of the command line as the path: with quotes it showed no dialog (manual check, 2026-12-17).
        using var process = Process.Start(new ProcessStartInfo("rundll32.exe", $"shell32.dll,OpenAs_RunDLL {path}") { UseShellExecute = false });
    }

    public void ShowInExplorer(string path)
    {
        using var process = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
    }

    public async Task CopyTextAsync(string text)
    {
        var clipboard = _topLevel()?.Clipboard;
        if (clipboard is null)
        {
            _logger.LogWarning("No window or clipboard: copy skipped");
            return;
        }

        await clipboard.SetTextAsync(text);
    }
}
