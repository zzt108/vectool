namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Operating system actions on a single file.</summary>
public interface IFileShellService
{
    void OpenFile(string path);

    void ShowInExplorer(string path);

    Task CopyTextAsync(string text);
}
