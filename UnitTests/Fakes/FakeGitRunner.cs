// ✅ FULL FILE VERSION
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VecTool.Core.Abstractions;

namespace UnitTests.Fakes
{
    public sealed class FakeGitRunner : IGitRunner
    {
        private readonly string branch;

        public FakeGitRunner(string branch = "unknown")
        {
            this.branch = string.IsNullOrWhiteSpace(branch) ? "unknown" : branch;
        }

        public Task<string> GetCurrentBranchAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(branch);

        public Task<string> GetCurrentBranchAsync(string workingDirectory, CancellationToken cancellationToken = default)
            => Task.FromResult(branch);

        public string? RepoRoot { get; set; }
        public IReadOnlyList<string> ChangedFiles { get; set; } = new List<string>();
        public ISet<string> ExistingBranches { get; } = new HashSet<string> { "master" };

        public Task<string?> GetRepoRootAsync(string directory, CancellationToken cancellationToken = default)
            => Task.FromResult(RepoRoot);

        public Task<IReadOnlyList<string>> GetChangedFilesAsync(string repoRoot, string baseBranch, CancellationToken cancellationToken = default)
            => Task.FromResult(ChangedFiles);

        public Task<bool> BranchExistsAsync(string repoRoot, string name, CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingBranches.Contains(name));
    }
}
