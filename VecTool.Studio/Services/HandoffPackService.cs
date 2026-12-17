using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

public sealed class HandoffPackService : IHandoffPackService
{
    private readonly HandoffPackBuilder _builder;

    public HandoffPackService(HandoffPackBuilder builder) => _builder = builder;

    public Task<string?> ResolveRepoRootAsync(string folder) => _builder.ResolveRepoRootAsync(folder);

    public string? FindActiveFeatureFolder(string repoRoot) => _builder.FindActiveFeatureFolder(repoRoot);

    public Task<RepomixResult?> BuildAsync(string repoRoot, string? featureFolder, string outputPath, VectorStoreConfig config) =>
        _builder.BuildAsync(repoRoot, featureFolder, outputPath, config);

    public Task<RepomixResult?> BuildOverviewAsync(string repoRoot, string outputPath, VectorStoreConfig config) =>
        _builder.BuildOverviewAsync(repoRoot, outputPath, config);
}
