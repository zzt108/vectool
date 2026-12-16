namespace VecTool.Studio.ViewModels.Seams;

public interface IWatchedFileSystem
{
    /// <summary>Recursive; inaccessible subfolders are skipped, excluded folder names are not entered. Throws when <paramref name="folder"/> itself cannot be read.</summary>
    IEnumerable<string> EnumerateFiles(string folder, IReadOnlyCollection<string> excludedFolderNames);

    bool FileExists(string path);

    bool DirectoryExists(string path);

    long GetLength(string path);

    /// <summary>The later of creation and last write time.</summary>
    DateTimeOffset GetTimestamp(string path);
}
