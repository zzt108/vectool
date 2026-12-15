// ✅ FULL FILE VERSION
// File: Core/Abstractions/IGitRunner.cs
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace VecTool.Core.Abstractions
{
    /// <summary>
    /// Abstraction for reading Git repository information in a side-effect free manner. 
    /// </summary>
    public interface IGitRunner
    {
        /// <summary>
        /// Returns the current branch name from the configured repository context or "unknown" on errors. 
        /// </summary>
        //Task<string> GetCurrentBranchAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns the current branch name for the provided working directory or "unknown" on errors. 
        /// </summary>
        Task<string> GetCurrentBranchAsync(string workingDirectory, CancellationToken cancellationToken = default);

        /// <summary>Returns the repository root containing <paramref name="directory"/>, or null if it is not inside a git repository (or git is missing).</summary>
        Task<string?> GetRepoRootAsync(string directory, CancellationToken cancellationToken = default);

        /// <summary>
        /// Files changed against <paramref name="baseBranch"/> (committed on the branch, uncommitted, untracked), without deleted files.
        /// Paths are relative to <paramref name="repoRoot"/>, use forward slashes, and appear once.
        /// </summary>
        Task<IReadOnlyList<string>> GetChangedFilesAsync(string repoRoot, string baseBranch, CancellationToken cancellationToken = default);

        /// <summary>True if a local branch named <paramref name="name"/> exists.</summary>
        Task<bool> BranchExistsAsync(string repoRoot, string name, CancellationToken cancellationToken = default);
    }
}
