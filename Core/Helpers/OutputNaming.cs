using Microsoft.Extensions.Logging;
using VecTool.Configuration;

namespace VecTool.Core.Helpers
{
    /// <summary>
    /// Pure naming parts of the generated-file path ({profile}_{branch}), shared by shells that
    /// cannot reuse the WinForms <c>MainForm</c> copies. The Generated folder join stays with the caller.
    /// </summary>
    public static class OutputNaming
    {
        public const string UnknownBranch = "unknown";
        public const string DefaultProfile = "default";

        /// <summary>Same rules as WinForms <c>MainForm.SanitizeFileName</c> (replacement '_'); null when nothing usable is left.</summary>
        public static string? SanitizeFileName(string? input)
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

        /// <summary>Builds <c>{profile}_{branch}</c>; blank parts fall back to "default" / "unknown".</summary>
        public static string BuildBaseName(string? profileName, string? branchName) =>
            $"{SanitizeFileName(profileName) ?? DefaultProfile}_{SanitizeFileName(branchName) ?? UnknownBranch}";

        /// <summary>
        /// Current Git branch of the profile's working directory, or "unknown". Never throws:
        /// a failing lookup is logged at Warning and yields the fallback.
        /// </summary>
        /// <param name="gitBranch">Returns the branch for a directory; default uses <see cref="GitRunner"/>.</param>
        public static async Task<string> GetCurrentBranchNameAsync(
            VectorStoreConfig config,
            ILogger logger,
            Func<string, Task<string?>>? gitBranch = null)
        {
            gitBranch ??= async dir => await new GitRunner(dir).GetCurrentBranchAsync().ConfigureAwait(false);
            var folders = config.FolderPaths ?? new List<string>();
            try
            {
                var preferred = Configuration.ResolvePreferredWorkingDirectory(folders);
                string dir;
                if (!string.IsNullOrWhiteSpace(preferred))
                {
                    dir = preferred;
                }
                else
                {
                    // Never fall back to the app's own folder: it is VecTool's repo, not the profile's.
                    var solutionPath = Configuration.FindSolutionFiles(config).FirstOrDefault();
                    if (solutionPath is null)
                    {
                        return UnknownBranch;
                    }

                    dir = Path.GetDirectoryName(solutionPath)!;
                }

                var branch = await gitBranch(dir).ConfigureAwait(false);
                return string.IsNullOrWhiteSpace(branch) ? UnknownBranch : branch;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Branch lookup failed for folders {Folders}; using '{Fallback}'", string.Join(";", folders), UnknownBranch);
                return UnknownBranch;
            }
        }
    }
}
