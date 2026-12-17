namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Which saved column widths apply to the grid, and which widths are worth saving. Pure: no UI types.</summary>
public static class ColumnWidthState
{
    /// <summary>The column that fills the remaining space (<c>*</c>); its width is never stored.</summary>
    public const string FillColumn = "File";

    /// <summary>Anything narrower is a collapsed or never-shown column and is not stored or applied.</summary>
    public const double MinWidth = 20;

    /// <summary>Saved widths for known headers: not <see cref="FillColumn"/>, at least <see cref="MinWidth"/>.</summary>
    public static IReadOnlyDictionary<string, int> ToApply(IReadOnlyDictionary<string, int> saved, IEnumerable<string> headers)
    {
        var known = headers.ToHashSet(StringComparer.Ordinal);
        return saved
            .Where(pair => known.Contains(pair.Key) && pair.Key != FillColumn && pair.Value >= MinWidth)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Whole-pixel widths of every column except <see cref="FillColumn"/>; non-finite or too narrow ones are skipped.</summary>
    public static IReadOnlyDictionary<string, int> ToSave(IEnumerable<(string Header, double Width)> columns)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (header, width) in columns)
        {
            if (header != FillColumn && double.IsFinite(width) && width >= MinWidth)
            {
                result[header] = (int)Math.Round(width, MidpointRounding.AwayFromZero);
            }
        }

        return result;
    }
}
