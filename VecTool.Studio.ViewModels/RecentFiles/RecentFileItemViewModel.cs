using System.Globalization;
using VecTool.RecentFiles;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>One row of the recent files list; immutable, rebuilt on refresh.</summary>
public sealed class RecentFileItemViewModel
{
    public RecentFileItemViewModel(RecentFileInfo file, string? project, bool exists)
    {
        FilePath = file.FilePath;
        FileName = file.FileName;
        FileType = file.FileType;
        DisplayType = file.FileType == RecentFileType.Unknown
            ? file.FileType.MapExtensionToType(Path.GetExtension(file.FileName), file.FileName)
            : file.FileType;
        SizeBytes = file.FileSizeBytes;
        GeneratedAt = file.GeneratedAt;
        Project = project;
        Exists = exists;
    }

    public string FilePath { get; }

    public string FileName { get; }

    public RecentFileType FileType { get; }

    /// <summary>The stored type, or the one mapped from the name when unknown; drives the colour.</summary>
    public RecentFileType DisplayType { get; }

    public string TypeText => DisplayType.ToString();

    public long SizeBytes { get; }

    public string SizeText => string.Create(CultureInfo.InvariantCulture, $"{SizeBytes / 1024.0:0.0} KB");

    public DateTimeOffset GeneratedAt { get; }

    public string GeneratedText => GeneratedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public string? Project { get; }

    public bool Exists { get; }
}
