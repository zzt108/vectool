// ✅ FULL FILE VERSION
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VecTool.Core
{
    /// <summary>
    /// Git-specific command wrappers for GitRunner.
    /// </summary>
    public sealed partial class GitRunner
    {
        /// <summary>
        /// Checks if a directory is a Git repository.
        /// </summary>
        public static bool IsGitRepository(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var gitDir = Path.Combine(path, ".git");
            return Directory.Exists(gitDir) || File.Exists(gitDir); // Supports submodules (file reference)
        }

        /// <summary>
        /// Gets the current branch name from the repository or "unknown" on errors.
        /// </summary>
        public async Task<string> GetCurrentBranchAsync(CancellationToken cancellationToken = default)
        {
            return await GetCurrentBranchAsync(workingDirectory, cancellationToken);
        }

        /// <summary>
        /// Returns the current branch name from the repository or "unknown" on errors.
        /// </summary>
        public async Task<string> GetCurrentBranchAsync(string workingDirectory, CancellationToken cancellationToken = default)
        {
            try
            {
                // Use an explicit runner bound to the provided directory to honor the parameter.
                var runner = new GitRunner(workingDirectory);
                var result = await runner.RunGitCommandAsync("branch --show-current").ConfigureAwait(false);
                return string.IsNullOrWhiteSpace(result) ? "unknown" : result.Trim();
            }
            catch
            {
                return "unknown";
            }
        }

        /// <inheritdoc />
        public async Task<string?> GetRepoRootAsync(string directory, CancellationToken cancellationToken = default)
        {
            try
            {
                var runner = new GitRunner(directory);
                var result = await runner.RunGitCommandAsync("rev-parse --show-toplevel").ConfigureAwait(false);
                return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
            }
            catch
            {
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<bool> BranchExistsAsync(string repoRoot, string name, CancellationToken cancellationToken = default)
        {
            try
            {
                var runner = new GitRunner(repoRoot);
                await runner.RunGitCommandAsync($"rev-parse --verify --quiet \"refs/heads/{name}\"").ConfigureAwait(false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<string>> GetChangedFilesAsync(string repoRoot, string baseBranch, CancellationToken cancellationToken = default)
        {
            var runner = new GitRunner(repoRoot);
            const string git = "-c core.quotepath=false";

            var committed = await runner.RunGitCommandAsync($"{git} diff --name-only --diff-filter=d \"{baseBranch}...HEAD\"").ConfigureAwait(false);
            var uncommitted = await runner.RunGitCommandAsync($"{git} diff --name-only --diff-filter=d HEAD").ConfigureAwait(false);
            var untracked = await runner.RunGitCommandAsync($"{git} ls-files --others --exclude-standard").ConfigureAwait(false);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var line in committed.Split('\n').Concat(uncommitted.Split('\n')).Concat(untracked.Split('\n')))
            {
                var path = line.Trim().Replace('\\', '/');
                if (path.Length == 0) continue;
                // Keep only real files on disk: drops submodules/nested repos (directories) and
                // files added on the branch but deleted in the working tree since.
                if (!File.Exists(Path.Combine(repoRoot, path))) continue;
                if (seen.Add(path)) result.Add(path);
            }

            return result;
        }

        /// <summary>
        /// Gets the git status output (staged, unstaged, untracked files).
        /// </summary>
        public async Task<string> GetStatusAsync()
        {
            return await RunGitCommandAsync("status").ConfigureAwait(false);
        }

        /// <summary>
        /// Gets the git diff output for uncommitted changes.
        /// </summary>
        public async Task<string> GetDiffAsync()
        {
            return await RunGitCommandAsync("diff").ConfigureAwait(false);
        }

        /// <summary>
        /// Gets the status of Git submodules.
        /// </summary>
        public async Task<string> GetSubmodulesAsync()
        {
            return await RunGitCommandAsync("submodule status").ConfigureAwait(false);
        }
    }
}
