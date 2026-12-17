namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Persists the Recent Files grid layout between runs.</summary>
public interface IRecentFilesLayoutStore
{
    /// <summary>Saved width in pixels per column header; empty when nothing was saved. Never throws.</summary>
    IReadOnlyDictionary<string, int> LoadColumnWidths();

    /// <summary>Replaces the saved widths; other saved layout values stay. Never throws.</summary>
    void SaveColumnWidths(IReadOnlyDictionary<string, int> widths);
}
