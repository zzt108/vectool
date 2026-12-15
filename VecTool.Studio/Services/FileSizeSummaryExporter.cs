using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Runs the synchronous <see cref="FileSizeSummaryHandler"/> off the UI thread (the handler reports its own progress).</summary>
public sealed class FileSizeSummaryExporter : IFileSizeSummaryExporter
{
    private readonly FileSizeSummaryHandler _handler;

    public FileSizeSummaryExporter(FileSizeSummaryHandler handler) => _handler = handler;

    public Task ExportAsync(string outputPath, VectorStoreConfig config) =>
        Task.Run(() => _handler.GenerateFileSizeSummary(config.FolderPaths, outputPath, config));
}
