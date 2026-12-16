using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests.Fakes;

internal sealed class FakeFolderWatcher : IFolderWatcher
{
    public List<IReadOnlyList<string>> Watched { get; } = new();

    public bool Disposed { get; private set; }

    public event EventHandler<IReadOnlyList<string>>? FilesChanged;

    public void Watch(IReadOnlyCollection<string> folders) => Watched.Add(folders.ToList());

    public void Raise(params string[] paths) => FilesChanged?.Invoke(this, paths);

    public void Dispose() => Disposed = true;
}
