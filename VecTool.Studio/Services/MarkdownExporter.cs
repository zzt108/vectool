using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Wraps <see cref="MDHandler"/> (its export method is not virtual, so it cannot be mocked directly).</summary>
public sealed class MarkdownExporter : IMarkdownExporter
{
    private readonly MDHandler _handler;

    public MarkdownExporter(MDHandler handler) => _handler = handler;

    public Task ExportAsync(string outputPath, VectorStoreConfig config) =>
        _handler.ExportSelectedFoldersAsync(outputPath, config);
}
