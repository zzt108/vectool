using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

public sealed class RepomixExporter : IRepomixExporter
{
    private readonly RepomixHandler _handler;

    public RepomixExporter(RepomixHandler handler) => _handler = handler;

    public Task<RepomixResult?> ExportAsync(string targetDir, string outputPath, VectorStoreConfig config, RepomixOptions options, CancellationToken ct) =>
        _handler.RunRepomixAsync(targetDir, outputPath, config, options, ct);
}
