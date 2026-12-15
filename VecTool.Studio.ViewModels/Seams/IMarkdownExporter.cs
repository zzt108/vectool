using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface IMarkdownExporter
{
    Task ExportAsync(string outputPath, VectorStoreConfig config);
}
