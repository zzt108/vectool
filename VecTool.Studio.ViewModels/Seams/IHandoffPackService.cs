using VecTool.Handlers;

namespace VecTool.Studio.ViewModels.Seams;

public interface IHandoffPackService
{
    Task<string?> ResolveRepoRootAsync(string folder);

    string? FindActiveFeatureFolder(string repoRoot);

    Task<RepomixResult?> BuildAsync(string repoRoot, string? featureFolder, string outputPath);

    Task<RepomixResult?> BuildOverviewAsync(string repoRoot, string outputPath);
}
