using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Settings;

/// <summary>One line of the effective-exclusions preview.</summary>
public sealed record PreviewRow(string Pattern, string Kind, string Source, string? Note)
{
    public string SourceDisplay => Note is null ? Source : $"{Source} ({Note})";
}

/// <summary>Pure preview logic of the Settings tab: rows from a resolved set, the text filter and the summary line.</summary>
public static class ExclusionPreviewBuilder
{
    /// <summary>Folder rows first, then file rows; an extra the edit copy lists that a higher layer already covers gets a note.</summary>
    public static List<PreviewRow> Build(EffectiveExclusionSet set, VectorStoreConfig edit)
    {
        var rows = new List<PreviewRow>();
        AddRows(rows, set.Folders, edit.ExcludedFolders, "folder");
        AddRows(rows, set.Files, edit.ExcludedFiles, "file");
        return rows;
    }

    /// <summary>Rows whose pattern, kind or source text contains the filter (trimmed, case-insensitive); a blank filter keeps all.</summary>
    public static List<PreviewRow> Filter(IEnumerable<PreviewRow> rows, string? filter)
    {
        var text = filter?.Trim() ?? string.Empty;
        return rows.Where(r => Matches(r, text)).ToList();
    }

    /// <summary>"12 entries", or "3 of 12 entries" when the filter hides rows.</summary>
    public static string Summary(int shown, int total) =>
        shown == total ? $"{total} entries" : $"{shown} of {total} entries";

    private static void AddRows(List<PreviewRow> rows, IReadOnlyList<EffectiveEntry> entries, List<string> extras, string kind)
    {
        foreach (var entry in entries)
        {
            var coveredExtra = entry.Layer != ExclusionLayer.Profile && extras.Contains(entry.Pattern, ExclusionPatterns.Comparer);
            var source = SourceText(entry);
            rows.Add(new PreviewRow(entry.Pattern, kind, source, coveredExtra ? $"already in {source}" : null));
        }
    }

    private static string SourceText(EffectiveEntry entry) =>
        entry.Layer == ExclusionLayer.Preset ? "preset: " + entry.PresetName : entry.Source;

    private static bool Matches(PreviewRow row, string filter) =>
        filter.Length == 0
        || row.Pattern.Contains(filter, StringComparison.OrdinalIgnoreCase)
        || row.Kind.Contains(filter, StringComparison.OrdinalIgnoreCase)
        || row.SourceDisplay.Contains(filter, StringComparison.OrdinalIgnoreCase);
}
