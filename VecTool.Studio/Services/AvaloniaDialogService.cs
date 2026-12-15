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

    public async Task<string?> PickOpenFileAsync(string title, string? suggestedPath, IReadOnlyList<FileFilter> filters)
    {
        var top = _owner();
        if (top is null)
        {
            _logger.LogWarning("No window: open picker '{Title}' skipped", title);
            return null;
        }

        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = filters
                .Select(f => new FilePickerFileType(f.Name) { Patterns = f.Patterns.ToList() })
                .ToList(),
        };
        var dir = string.IsNullOrEmpty(suggestedPath) ? null : Path.GetDirectoryName(suggestedPath);
        if (!string.IsNullOrEmpty(dir))
        {
            options.SuggestedStartLocation = await top.StorageProvider.TryGetFolderFromPathAsync(dir);
        }

        var files = await top.StorageProvider.OpenFilePickerAsync(options);
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync(string title, string? startFolder)
    {
        var top = _owner();
        if (top is null)
        {
            _logger.LogWarning("No window: folder picker '{Title}' skipped", title);
            return null;
        }

        var options = new FolderPickerOpenOptions { Title = title, AllowMultiple = false };
        if (!string.IsNullOrEmpty(startFolder))
        {
            options.SuggestedStartLocation = await top.StorageProvider.TryGetFolderFromPathAsync(startFolder);
        }

        var folders = await top.StorageProvider.OpenFolderPickerAsync(options);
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
