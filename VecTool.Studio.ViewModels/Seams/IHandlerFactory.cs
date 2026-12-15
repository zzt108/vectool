using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface IHandlerFactory
{
    IMarkdownExporter CreateMarkdownExporter();

    IGitChangesExporter CreateGitChangesExporter();

    IFileSizeSummaryExporter CreateFileSizeSummaryExporter();

    /// <param name="sanitizedBranch">File-name-safe branch name; <paramref name="config"/> only supplies the folders for the progress text.</param>
    ITestRunner CreateTestRunner(string solutionPath, string outputPath, string sanitizedBranch, string profileName, VectorStoreConfig config);

    IRepomixExporter CreateRepomixExporter();

    /// <param name="firstFolder">The git runner works in this folder.</param>
    IHandoffPackService CreateHandoffPackService(string firstFolder);
}
