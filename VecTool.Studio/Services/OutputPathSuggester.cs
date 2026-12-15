using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Configuration.Logging;
using VecTool.Core.Configuration;
using VecTool.Core.Helpers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Same naming as WinForms: <c>{profile}_{branch}</c> + type suffix under the Generated folder (wiring only; naming is in <see cref="OutputNaming"/>).</summary>
public sealed class OutputPathSuggester : IOutputPathSuggester
{
    private static readonly ILogger Logger = AppLogger.For<OutputPathSuggester>();

    public Task<string> GetBranchNameAsync(VectorStoreConfig config) =>
        OutputNaming.GetCurrentBranchNameAsync(config, Logger);

    public async Task<string> SuggestAsync(string profileName, VectorStoreConfig config, RecentFileType fileType, string suffix)
    {
        var branch = await GetBranchNameAsync(config).ConfigureAwait(false);
        // BuildOutputPath returns a bare file name (no folder) when no date is given: put it under the Generated folder.
        var fileName = RecentFilesOutputManager.Factory().BuildOutputPath(OutputNaming.BuildBaseName(profileName, branch) + suffix, fileType);
        return Path.Combine(RecentFilesConfig.FromAppConfig().OutputPath, fileName);
    }
}
