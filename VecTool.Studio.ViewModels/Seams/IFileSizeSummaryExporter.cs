using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface IFileSizeSummaryExporter
{
    Task ExportAsync(string outputPath, VectorStoreConfig config);
}
