using Microsoft.Extensions.Logging;
using VecTool.Handlers;
using VecTool.Handlers.Traversal;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Builds handlers with <c>new</c>: <see cref="MDHandler"/> needs a non-generic ILogger, DI cannot build it.</summary>
public sealed class HandlerFactory : IHandlerFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly IUserInterface _ui;
    private readonly IRecentFilesManager _recentFiles;
    private readonly IFileSystemTraverser _traverser;

    public HandlerFactory(
        ILoggerFactory loggerFactory,
        IUserInterface ui,
        IRecentFilesManager recentFiles,
        IFileSystemTraverser traverser)
    {
        _loggerFactory = loggerFactory;
        _ui = ui;
        _recentFiles = recentFiles;
        _traverser = traverser;
    }

    public IMarkdownExporter CreateMarkdownExporter() =>
        new MarkdownExporter(new MDHandler(_loggerFactory.CreateLogger<MDHandler>(), _ui, _recentFiles, _traverser));
}
