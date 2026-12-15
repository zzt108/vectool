using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Git diff export plus Markdown export of the selected folders, run in parallel.</summary>
public interface IGitChangesExporter
{
    Task ExportAsync(string gitPath, string mdPath, VectorStoreConfig config);
}
