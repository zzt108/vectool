namespace VecTool.RecentFiles;

using System;
using System.Collections.Generic;

/// <summary>One file of a batch registration.</summary>
public sealed record RecentFileRegistration(
    string FilePath,
    RecentFileType FileType,
    IReadOnlyList<string> SourceFolders,
    long FileSizeBytes,
    DateTime GeneratedAtUtc);
