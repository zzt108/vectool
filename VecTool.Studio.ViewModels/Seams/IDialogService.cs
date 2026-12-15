using VecTool.Handlers;

namespace VecTool.Studio.ViewModels.Seams;

public interface IDialogService
{
    /// <summary>Returns the chosen path, or null when the user cancelled.</summary>
    Task<string?> PickSaveFileAsync(string title, string suggestedPath, IReadOnlyList<FileFilter> filters);

    /// <summary>Returns the chosen path, or null when the user cancelled.</summary>
    Task<string?> PickOpenFileAsync(string title, string? suggestedPath, IReadOnlyList<FileFilter> filters);

    /// <summary>Returns the chosen folder, or null when the user cancelled. <paramref name="startFolder"/> null = picker default.</summary>
    Task<string?> PickFolderAsync(string title, string? startFolder);

    /// <summary>Yes/No question; false when the user answers No or no window is available.</summary>
    Task<bool> ConfirmAsync(string title, string message);

    Task ShowMessageAsync(string title, string message, MessageType type);
}
