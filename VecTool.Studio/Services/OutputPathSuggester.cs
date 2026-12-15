using VecTool.Configuration;
using VecTool.Core;
using VecTool.Core.Configuration;
using CoreConfiguration = VecTool.Core.Helpers.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Same naming as WinForms: <c>{profile}_{branch}</c> + type suffix under the Generated folder.</summary>
public sealed class OutputPathSuggester : IOutputPathSuggester
{
    public async Task<string> SuggestAsync(string profileName, VectorStoreConfig config, RecentFileType fileType)
    {
        var vsName = SanitizeFileName(profileName);
        var branch = SanitizeFileName(await GetCurrentBranchNameAsync(config).ConfigureAwait(false));
        // BuildOutputPath returns a bare file name (no folder) when no date is given: put it under the Generated folder.
        var fileName = RecentFilesOutputManager.Factory().BuildOutputPath($"{vsName}_{branch}", fileType);
        return Path.Combine(RecentFilesConfig.FromAppConfig().OutputPath, fileName);
    }

    private static async Task<string> GetCurrentBranchNameAsync(VectorStoreConfig config)
    {
        try
        {
            var preferred = CoreConfiguration.ResolvePreferredWorkingDirectory(config.FolderPaths ?? new List<string>());
            if (!string.IsNullOrWhiteSpace(preferred))
            {
                var branch = await new GitRunner(preferred).GetCurrentBranchAsync().ConfigureAwait(false);
                return string.IsNullOrWhiteSpace(branch) ? "unknown" : branch;
            }

            var solutionPath = CoreConfiguration.FindSolutionFiles(config).FirstOrDefault();
            var dir = solutionPath is null ? AppDomain.CurrentDomain.BaseDirectory : Path.GetDirectoryName(solutionPath)!;
            var fallback = await new GitRunner(dir).GetCurrentBranchAsync().ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(fallback) ? "unknown" : fallback;
        }
        catch
        {
            return "unknown";
        }
    }

    // Mirrors OaiUI MainForm.SanitizeFileName (replacement '_').
    private static string? SanitizeFileName(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return null;
        }

        var sanitized = input;
        foreach (var ch in Path.GetInvalidFileNameChars().Concat(new[] { '\r', '\n', '\t' }))
        {
            sanitized = sanitized.Replace(ch, '_');
        }

        while (sanitized.Contains("__", StringComparison.Ordinal))
        {
            sanitized = sanitized.Replace("__", "_", StringComparison.Ordinal);
        }

        sanitized = sanitized.Trim('_', '.', ' ');
        return string.IsNullOrWhiteSpace(sanitized) ? null : sanitized;
    }
}
