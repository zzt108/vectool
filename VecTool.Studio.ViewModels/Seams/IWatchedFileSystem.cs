namespace VecTool.Studio.ViewModels.Seams;

public interface IWatchedFileSystem
{
    /// <summary>Recursive; inaccessible subfolders are skipped, excluded folder names are not entered. Throws when <paramref name="folder"/> itself cannot be read.</summary>
    IEnumerable<string> EnumerateFiles(string folder, IReadOnlyCollection<string> excludedFolderNames);

    bool FileExists(string path);

    bool DirectoryExists(string path);

    /// <summary>
    /// UNC (<c>\\server\share</c>, <c>\\?\UNC\...</c>) or a drive whose type is Network. Never blocks on the network
    /// and never throws: false for anything it cannot classify.
    /// </summary>
    bool IsNetworkPath(string path);

    long GetLength(string path);

    /// <summary>The later of creation and last write time.</summary>
    DateTimeOffset GetTimestamp(string path);
}
