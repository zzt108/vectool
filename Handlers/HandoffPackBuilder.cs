using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VecTool.Configuration;
using VecTool.Core.Abstractions;

namespace VecTool.Handlers
{
    /// <summary>
    /// Collects the inputs of an LLM handoff pack / project overview and hands them to Repomix.
    /// Does no process work itself: Repomix goes through <see cref="IRepomixRunner"/>, git through <see cref="IGitRunner"/>.
    /// </summary>
    public sealed partial class HandoffPackBuilder
    {
        private static readonly Regex FeatureFolderName = new(@"^\d{2}-\d{2}-\d{2} ", RegexOptions.Compiled);

        private readonly IRepomixRunner repomix;
        private readonly IGitRunner git;
        private readonly IUserInterface userInterface;
        private readonly string userClaudeMdPath;

        public HandoffPackBuilder(
            IRepomixRunner repomix,
            IGitRunner git,
            IUserInterface userInterface,
            string? userClaudeMdPath = null)
        {
            this.userClaudeMdPath = userClaudeMdPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "CLAUDE.md");
            this.repomix = repomix ?? throw new ArgumentNullException(nameof(repomix));
            this.git = git ?? throw new ArgumentNullException(nameof(git));
            this.userInterface = userInterface ?? throw new ArgumentNullException(nameof(userInterface));
        }

        /// <summary>Returns the git repository root containing the folder; shows an error and returns null if there is none.</summary>
        public async Task<string?> ResolveRepoRootAsync(string anyFolderInRepo, CancellationToken ct = default)
        {
            var root = await git.GetRepoRootAsync(anyFolderInRepo, ct).ConfigureAwait(false);
            if (root == null)
            {
                userInterface.ShowMessage(
                    $"This action needs a git repository (git must be installed and the folder inside a repo):\n{anyFolderInRepo}",
                    "Not a Git Repository",
                    MessageType.Error);
            }

            return root;
        }

        /// <summary>The newest ".doc/YY-MM-DD name" folder (by name), or null if there is none.</summary>
        public string? FindActiveFeatureFolder(string repoRoot)
        {
            var docDir = Path.Combine(repoRoot, ".doc");
            if (!Directory.Exists(docDir)) return null;

            return Directory.EnumerateDirectories(docDir)
                .Where(d => FeatureFolderName.IsMatch(Path.GetFileName(d)))
                .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
                .FirstOrDefault();
        }

        /// <summary>
        /// Builds the handoff pack: instruction header + active feature folder + changed files in full + uncommitted diff.
        /// </summary>
        /// <param name="featureFolder">Absolute feature folder path, or null to build without feature docs (warns).</param>
        public async Task<RepomixResult?> BuildAsync(
            string repoRoot, string? featureFolder, string outputPath, VectorStoreConfig? config = null, CancellationToken ct = default)
        {
            var warnings = new List<string>();
            var include = new List<string>();

            var featureRelative = featureFolder != null && Directory.Exists(featureFolder)
                ? ToRepoRelative(repoRoot, featureFolder)
                : null;
            if (featureRelative != null && !featureRelative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(featureRelative))
                include.Add(featureRelative + "/**");
            else
                warnings.Add("No feature folder inside the repository: the pack has no feature docs.");

            string baseBranch;
            IReadOnlyList<string> changed;
            try
            {
                baseBranch = await git.BranchExistsAsync(repoRoot, "master", ct).ConfigureAwait(false) ? "master"
                    : await git.BranchExistsAsync(repoRoot, "main", ct).ConfigureAwait(false) ? "main"
                    : "HEAD";
                if (baseBranch == "HEAD")
                    warnings.Add("Neither 'master' nor 'main' exists: only uncommitted and untracked files are included.");

                changed = await git.GetChangedFilesAsync(repoRoot, baseBranch, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                userInterface.ShowMessage($"Could not read the changed files from git:\n{ex.Message}", "Git Error", MessageType.Error);
                return null;
            }

            include.AddRange(changed);

            // An empty include list means "everything" to Repomix: never run with one.
            if (include.Count == 0)
            {
                userInterface.ShowMessage(
                    string.Join("\n", warnings.Append("Nothing to hand off: no feature folder and no changed files.")),
                    "Handoff Pack",
                    MessageType.Warning);
                return null;
            }

            // Repomix cannot match names with {a,b} (brace expansion): tell the user instead of dropping silently.
            var braces = include.Where(i => i.Contains('{')).ToList();
            if (braces.Count > 0)
                warnings.Add("Not included (a '{' in the name breaks Repomix matching): " + string.Join(", ", braces));

            var instruction = HandoffResources.HandoffInstructions;
            instruction = AppendFile(instruction, "User instructions (~/.claude/CLAUDE.md)", userClaudeMdPath);
            instruction = AppendFile(instruction, "Project instructions (CLAUDE.md)", Path.Combine(repoRoot, "CLAUDE.md"));

            AddOutputInsideRepoWarning(warnings, repoRoot, outputPath);

            if (warnings.Count > 0)
                userInterface.ShowMessage(string.Join("\n", warnings), "Handoff Pack", MessageType.Warning);

            var instructionFile = TempFile(".md");
            var configFile = TempFile(".json");
            try
            {
                await File.WriteAllTextAsync(instructionFile, instruction, new UTF8Encoding(false), ct).ConfigureAwait(false);
                await File.WriteAllTextAsync(configFile, JsonSerializer.Serialize(new { include }), new UTF8Encoding(false), ct).ConfigureAwait(false);

                var options = new RepomixOptions(
                    RemoveEmptyLines: true,
                    Include: include,
                    IncludeDiffs: true,
                    InstructionFilePath: instructionFile,
                    ConfigFilePath: configFile);

                return await repomix.RunRepomixAsync(repoRoot, outputPath, config, options, ct).ConfigureAwait(false);
            }
            finally
            {
                TryDelete(instructionFile);
                TryDelete(configFile);
            }
        }

        /// <summary>
        /// Builds the project overview: whole repository, lean (compressed) like the lean export,
        /// instruction header = overview text + project CLAUDE.md only.
        /// </summary>
        public async Task<RepomixResult?> BuildOverviewAsync(
            string repoRoot, string outputPath, VectorStoreConfig? config = null, CancellationToken ct = default)
        {
            var instruction = AppendFile(
                HandoffResources.OverviewInstructions, "Project instructions (CLAUDE.md)", Path.Combine(repoRoot, "CLAUDE.md"));

            var overviewWarnings = new List<string>();
            AddOutputInsideRepoWarning(overviewWarnings, repoRoot, outputPath);
            if (overviewWarnings.Count > 0)
                userInterface.ShowMessage(string.Join("\n", overviewWarnings), "Project Overview", MessageType.Warning);

            var instructionFile = TempFile(".md");
            try
            {
                await File.WriteAllTextAsync(instructionFile, instruction, new UTF8Encoding(false), ct).ConfigureAwait(false);

                var options = RepomixOptions.Lean with { InstructionFilePath = instructionFile };
                return await repomix.RunRepomixAsync(repoRoot, outputPath, config, options, ct).ConfigureAwait(false);
            }
            finally
            {
                TryDelete(instructionFile);
            }
        }

        /// <summary>A pack saved inside the repo is picked up by the next pack (5-10x bigger): tell the user.</summary>
        private static void AddOutputInsideRepoWarning(List<string> warnings, string repoRoot, string outputPath)
        {
            var root = Path.GetFullPath(repoRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(outputPath).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                warnings.Add("The output file is inside the repository: the next pack will include it. Save it outside the repo or delete it afterwards.");
        }

        private static string ToRepoRelative(string repoRoot, string path)
            => Path.GetRelativePath(repoRoot, path).Replace('\\', '/');

        private static string TempFile(string extension)
            => Path.Combine(Path.GetTempPath(), "vt-pack-" + Guid.NewGuid().ToString("N") + extension);

        private static void TryDelete(string path)
        {
            try { File.Delete(path); } catch { /* best effort */ }
        }

        /// <summary>Appends a CLAUDE.md under a heading; missing file is skipped; "@import" lines are removed.</summary>
        private static string AppendFile(string text, string heading, string path)
        {
            if (!File.Exists(path)) return text;

            var lines = File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith('@'));
            return text.TrimEnd() + "\n\n---\n\n# " + heading + "\n\n" + string.Join("\n", lines).Trim() + "\n";
        }
    }
}
