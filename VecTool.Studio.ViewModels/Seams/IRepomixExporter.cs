using VecTool.Configuration;
using VecTool.Handlers;

namespace VecTool.Studio.ViewModels.Seams;

public interface IRepomixExporter
{
    /// <returns>null when the handler already reported why nothing was produced.</returns>
    Task<RepomixResult?> ExportAsync(string targetDir, string outputPath, VectorStoreConfig config, RepomixOptions options, CancellationToken ct);
}
