using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;
using VecTool.Studio.Views;

namespace VecTool.Studio.Services;

/// <summary>
/// Avalonia implementation of <see cref="IDialogService"/>. The owner window is resolved lazily:
/// the DI container is built before the window exists. Without a window messages are only logged
/// and pickers return null.
/// </summary>
public sealed class AvaloniaDialogService : IDialogService
{
    private readonly Func<TopLevel?> _owner;
    private readonly ILogger<AvaloniaDialogService> _logger;

    public AvaloniaDialogService(Func<TopLevel?> owner, ILogger<AvaloniaDialogService> logger)
    {
        _owner = owner;
        _logger = logger;
    }

    public async Task<string?> PickSaveFileAsync(string title, string suggestedPath, IReadOnlyList<FileFilter> filters)
    {
        var top = _owner();
        if (top is null)
        {
            _logger.LogWarning("No window: save picker '{Title}' skipped", title);
            return null;
        }

        var dir = Path.GetDirectoryName(suggestedPath);
        var options = new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = Path.GetFileName(suggestedPath),
            DefaultExtension = filters.FirstOrDefault()?.Patterns.FirstOrDefault()?.TrimStart('*'),
            ShowOverwritePrompt = true,
            FileTypeChoices = filters
                .Select(f => new FilePickerFileType(f.Name) { Patterns = f.Patterns.ToList() })
                .ToList(),
        };
        if (!string.IsNullOrEmpty(dir))
        {
            options.SuggestedStartLocation = await top.StorageProvider.TryGetFolderFromPathAsync(dir);
        }

        var file = await top.StorageProvider.SaveFilePickerAsync(options);
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        var top = _owner();
        if (top is null)
        {
            _logger.LogWarning("No window: folder picker '{Title}' skipped", title);
            return null;
        }

        var folders = await top.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        _logger.LogInformation("{Title}: {Message}", title, message);
        if (_owner() is not Window owner)
        {
            return false;
        }

        var dialog = new MessageDialog(title, message, confirm: true);
        await dialog.ShowDialog(owner);
        return dialog.Confirmed;
    }

    public async Task ShowMessageAsync(string title, string message, MessageType type)
    {
        var level = type switch
        {
            MessageType.Warning => LogLevel.Warning,
            MessageType.Error => LogLevel.Error,
            _ => LogLevel.Information,
        };
        _logger.Log(level, "{Title}: {Message}", title, message);

        if (_owner() is Window owner)
        {
            await new MessageDialog(title, message).ShowDialog(owner);
        }
    }
}
