using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Core;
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

    public IGitChangesExporter CreateGitChangesExporter() =>
        new GitChangesExporter(
            new GitChangesHandler(_loggerFactory.CreateLogger<GitChangesHandler>(), _ui, _recentFiles),
            new MDHandler(_loggerFactory.CreateLogger<MDHandler>(), _ui, _recentFiles, _traverser),
            _ui);

    public IFileSizeSummaryExporter CreateFileSizeSummaryExporter() =>
        new FileSizeSummaryExporter(
            new FileSizeSummaryHandler(_loggerFactory.CreateLogger<FileSizeSummaryHandler>(), _ui, _recentFiles, _traverser));

    public ITestRunner CreateTestRunner(string solutionPath, string outputPath, string sanitizedBranch, string profileName, VectorStoreConfig config)
    {
        var logger = _loggerFactory.CreateLogger<TestRunnerHandler>();
        var handler = new TestRunnerHandler(
            logger, solutionPath, outputPath, new ProcessRunner(logger), _ui, _recentFiles, sanitizedBranch, profileName);
        return new TestRunnerAdapter(handler, _ui, config);
    }

    public IRepomixExporter CreateRepomixExporter() =>
        new RepomixExporter(CreateRepomixHandler());

    public IHandoffPackService CreateHandoffPackService(string firstFolder) =>
        new HandoffPackService(new HandoffPackBuilder(CreateRepomixHandler(), new GitRunner(firstFolder), _ui));

    private RepomixHandler CreateRepomixHandler() =>
        new(_loggerFactory.CreateLogger<RepomixHandler>(), _ui, _recentFiles);
}
