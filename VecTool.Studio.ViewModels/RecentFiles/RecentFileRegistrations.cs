using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Turns a path into a <see cref="RecentFileRegistration"/>.</summary>
public static class RecentFileRegistrations
{
    /// <summary>The type comes from the file name unless given; an unreadable length is 0.</summary>
    public static RecentFileRegistration Create(
        IWatchedFileSystem files,
        string path,
        IReadOnlyList<string> sources,
        DateTimeOffset generatedAt,
        RecentFileType? type = null)
    {
        long length;
        try
        {
            length = files.GetLength(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            length = 0;
        }

        return new RecentFileRegistration(
            path,
            type ?? RecentFileType.Unknown.MapExtensionToType(Path.GetExtension(path), Path.GetFileName(path)),
            sources,
            length,
            generatedAt.UtcDateTime);
    }
}
