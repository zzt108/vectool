using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Git diff export and Markdown export in parallel, as WinForms <c>ExecuteGitChangesAndMdParallelAsync</c>.</summary>
public sealed class GitChangesExporter : IGitChangesExporter
{
    private readonly GitChangesHandler _git;
    private readonly MDHandler _md;
    private readonly IUserInterface _ui;

    public GitChangesExporter(GitChangesHandler git, MDHandler md, IUserInterface ui)
    {
        _git = git;
        _md = md;
        _ui = ui;
    }

    public async Task ExportAsync(string gitPath, string mdPath, VectorStoreConfig config)
    {
        _ui.WorkStart("Generating Git changes and MD export...", config.FolderPaths);
        try
        {
            var gitTask = Task.Run(() => _git.GetGitChangesAsync(config.FolderPaths, gitPath, config));
            var mdTask = _md.ExportSelectedFoldersAsync(mdPath, config);
            await Task.WhenAll(gitTask, mdTask).ConfigureAwait(true);
        }
        finally
        {
            _ui.WorkFinish();
        }
    }
}
