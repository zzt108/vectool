namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Watches a set of folders recursively for new or changed files.</summary>
public interface IFolderWatcher : IDisposable
{
    /// <summary>Replaces the watched set.</summary>
    void Watch(IReadOnlyCollection<string> folders);

    /// <summary>Debounced batch of full paths, distinct ignoring case. Raised off the UI thread.</summary>
    event EventHandler<IReadOnlyList<string>>? FilesChanged;
}
