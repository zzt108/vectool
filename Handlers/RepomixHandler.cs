using LogCtxShared;
using Microsoft.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Configuration.Helpers;
using VecTool.Configuration.Logging;
using VecTool.Core;
using VecTool.Core.Abstractions;
using VecTool.RecentFiles;

namespace VecTool.Handlers
{
    /// <summary>
    /// Executes repomix CLI to generate AI-friendly codebase XML exports.
    /// Handles installation detection and provides user guidance.
    /// </summary>
    public sealed class RepomixHandler : IRepomixRunner
    {
        private static readonly ILogger logger = AppLogger.For<RepomixHandler>();

        private readonly IUserInterface userInterface;
        private readonly IRecentFilesManager recentFilesManager;
        private readonly IProcessRunner processRunner;

        public RepomixHandler(
            ILogger logger,
            IUserInterface userInterface,
            IRecentFilesManager recentFilesManager,
            IProcessRunner? processRunner = null)
        {
            this.userInterface = userInterface.ThrowIfNull(nameof(userInterface));
            this.recentFilesManager = recentFilesManager.ThrowIfNull(nameof(recentFilesManager));
            this.processRunner = processRunner ?? new ProcessRunner(logger);
        }

        /// <summary>
        /// Runs repomix on the specified target directory and saves output to destination.
        /// </summary>
        /// <param name="targetDirectory">Root directory to export (vector store folder).</param>
        /// <param name="outputPath">Full path for the output XML file.</param>
        /// <param name="vectorStoreConfig">Config for exclusions (optional).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <param name="options">Extra Repomix switches (default: plain export).</param>
        /// <returns>Output path and token count if successful, null on failure or if repomix is not found.</returns>
        public async Task<RepomixResult?> RunRepomixAsync(
            string targetDirectory,
            string outputPath,
            VectorStoreConfig? vectorStoreConfig = null,
            RepomixOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            using var _ = logger.SetContext()
                .Add("Operation", "RepomixHandler.RunRepomix")
                .Add("TargetDir", targetDirectory)
                .Add("OutputPath", outputPath);

            if (!Directory.Exists(targetDirectory))
            {
                logger.LogWarning($"Target directory does not exist: {targetDirectory}");
                userInterface.ShowMessage(
                    $"Target directory not found:\n{targetDirectory}",
                    "Directory Not Found",
                    MessageType.Error);
                return null;
            }

            // ✅ Step 1: Check if repomix/npx is available
            var (isAvailable, command) = await IsRepomixAvailableAsync(cancellationToken);
            if (!isAvailable)
            {
                logger.LogWarning("Repomix not found on system");
                ShowInstallationHelp();
                return null;
            }

            logger.LogInformation($"Using repomix command: {command}");

            try
            {
                userInterface.WorkStart($"Exporting codebase with Repomix...", new[] { targetDirectory });

                // ✅ Step 2: Build repomix command arguments
                var ignore = BuildIgnore(targetDirectory, vectorStoreConfig);
                var effectiveOptions = options ?? new RepomixOptions();
                var include = BuildIncludeGlobs(vectorStoreConfig, effectiveOptions);
                var includeWarning = IncludeWarning(include);
                if (includeWarning is not null)
                {
                    userInterface.ShowMessage(includeWarning, "Repomix Include List", MessageType.Warning);
                }

                var args = BuildRepomixArguments(targetDirectory, outputPath, command, effectiveOptions, ignore, include.Globs);
                logger.LogDebug($"Repomix args: {args}");
                if (args.Length > MaxSafeArgumentLength)
                {
                    logger.LogWarning($"Repomix argument line is {args.Length} chars (Windows limit is 8191); the run may fail.");
                }

                // ✅ Step 3: Execute repomix
                var result = await processRunner.RunAsync(
                    command,
                    args,
                    targetDirectory,
                    cancellationToken);

                if (result.ExitCode != 0)
                {
                    logger.LogWarning($"Repomix failed with exit code {result.ExitCode}:\n{result.StandardError}");
                    userInterface.ShowMessage(
                        $"Repomix execution failed:\n{result.StandardError}\n\nIf this is a flag error, update Repomix (npm i -g repomix).",
                        "Repomix Error",
                        MessageType.Error);
                    return null;
                }

                // ✅ Step 4: Verify output file was created
                if (!File.Exists(outputPath))
                {
                    logger.LogWarning($"Repomix completed but output file not found: {outputPath}");
                    userInterface.ShowMessage(
                        $"Output file was not created:\n{outputPath}",
                        "Output Missing",
                        MessageType.Error);
                    return null;
                }

                var fileInfo = new FileInfo(outputPath);
                logger.LogInformation($"Repomix export successful: {fileInfo.Length} bytes");

                // ✅ Step 5: Register in recent files
                recentFilesManager.RegisterGeneratedFile(
                    filePath: outputPath,
                    fileType: RecentFileType.Repomix_Xml,
                    sourceFolders: new[] { targetDirectory },
                    fileSizeBytes: fileInfo.Length,
                    generatedAtUtc: DateTime.UtcNow);

                recentFilesManager.Save();

                return new RepomixResult(outputPath, ParseTotalTokens(result.StandardOutput));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Repomix execution failed");
                userInterface.ShowMessage(
                    $"An error occurred:\n{ex.Message}",
                    "Error",
                    MessageType.Error);
                return null;
            }
            finally
            {
                userInterface.WorkFinish();
            }
        }

        /// <summary>
        /// Checks if repomix is available via global install or npx.
        /// Returns (isAvailable, command to use).
        /// </summary>
        /// <remarks>
        // Try global install first (more reliable on Windows).
        /// Fallback to npx if global install not found.
        /// Uses full path resolution to handle PATH inconsistencies.
        /// </remarks>
        private async Task<(bool isAvailable, string command)> IsRepomixAvailableAsync(
            CancellationToken cancellationToken)
        {
            using var _ = logger.SetContext().Add("Method", "IsRepomixAvailableAsync");

            // ✅ Step 1: Try global repomix install first (more reliable on Windows)
            logger.LogDebug("Checking for global 'repomix' installation...");
            var repomixPath = DetermineExecutablePath("repomix");

            if (!string.IsNullOrEmpty(repomixPath))
            {
                try
                {
                    var repomixResult = await processRunner.RunAsync(
                        repomixPath,
                        "--version",
                        Directory.GetCurrentDirectory(),
                        cancellationToken);

                    if (repomixResult.ExitCode == 0)
                    {
                        logger.LogInformation($"Global 'repomix' found at: {repomixPath}");
                        return (true, repomixPath);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"Global 'repomix' found but --version check failed: {repomixPath}");
                }
            }
            else
            {
                logger.LogDebug("Global 'repomix' not found in PATH");
            }

            // ✅ Step 2: Try npx as fallback
            logger.LogDebug("Checking for 'npx' availability...");
            var npxPath = DetermineExecutablePath("npx");

            if (!string.IsNullOrEmpty(npxPath))
            {
                try
                {
                    var npxResult = await processRunner.RunAsync(
                        npxPath,
                        "--version",
                        Directory.GetCurrentDirectory(),
                        cancellationToken);

                    if (npxResult.ExitCode == 0)
                    {
                        logger.LogInformation($"npx found at: {npxPath}");
                        return (true, npxPath);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"npx found but --version check failed: {npxPath}");
                }
            }
            else
            {
                logger.LogDebug("npx not found in PATH");
            }

            logger.LogWarning("Neither 'repomix' nor 'npx' found in PATH");
            return (false, string.Empty);
        }

        /// <summary>
        /// Resolves the full path of an executable in the system PATH.
        /// </summary>
        /// <param name="executableName">Name of executable (e.g., "repomix", "npx")</param>
        /// <returns>Full path if found, or null if not in PATH</returns>
        /// <remarks>
        // - Handles Windows .exe/.cmd extensions and Unix executables.
        /// Uses 'where' (Windows) or 'which' (Unix) to resolve paths.
        /// </remarks>
        private string? DetermineExecutablePath(string executableName)
        {
            using var _ = logger.SetContext().Add("Executable", executableName);

            try
            {
                var isWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

                if (isWindows)
                {
                    // On Windows, try common extensions
                    var extensions = new[] { ".cmd", ".exe", "" };

                    foreach (var ext in extensions)
                    {
                        var fullName = executableName + ext;
                        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                        var paths = pathValue.Split(Path.PathSeparator);

                        foreach (var dir in paths)
                        {
                            if (string.IsNullOrWhiteSpace(dir)) continue;

                            var candidatePath = Path.Combine(dir, fullName);
                            if (File.Exists(candidatePath))
                            {
                                logger.LogDebug($"Found executable: {candidatePath}");
                                return candidatePath;
                            }
                        }
                    }
                }
                else
                {
                    // On Unix, use 'which' command
                    var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                    var paths = pathValue.Split(Path.PathSeparator);

                    foreach (var dir in paths)
                    {
                        if (string.IsNullOrWhiteSpace(dir)) continue;

                        var candidatePath = Path.Combine(dir, executableName);
                        if (File.Exists(candidatePath))
                        {
                            logger.LogDebug($"Found executable: {candidatePath}");
                            return candidatePath;
                        }
                    }
                }

                logger.LogDebug($"Executable '{executableName}' not found in PATH");
                return null;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, $"Error resolving executable path for '{executableName}'");
                return null;
            }
        }

        /// <summary>
        /// Builds repomix CLI arguments with proper escaping and command-aware prefix.
        /// </summary>
        /// <param name="command">The command being used (npx path or repomix path)</param>
        /// <remarks>
        /// 🔄 MODIFY - Only include "repomix" subcommand when using npx.
        /// For direct repomix executable, skip the subcommand prefix.
        /// </remarks>
        internal static string BuildRepomixArguments(
            string targetDirectory,
            string outputPath,
            string command,
            RepomixOptions options,
            IReadOnlyList<string>? ignoreGlobs = null,
            IReadOnlyList<string>? includeGlobs = null)
        {
            using var _ = logger.SetContext()
                .Add("Command", command)
                .Add("TargetDirectory", targetDirectory)
                .Add("OutputPath", outputPath);

            // Only include "repomix" subcommand for npx
            var isNpx = command.Contains("npx", StringComparison.OrdinalIgnoreCase);
            var args = isNpx ? "repomix " : "";

            // ✅ Explicit XML output style (default, but be explicit)
            args += "--style xml ";

            if (options.ConfigFilePath != null) args += $"--config \"{Normalize(options.ConfigFilePath)}\" ";
            if (options.Compress) args += "--compress ";
            if (options.RemoveComments) args += "--remove-comments ";
            if (options.RemoveEmptyLines) args += "--remove-empty-lines ";
            if (options.IncludeDiffs) args += "--include-diffs ";
            if (options.InstructionFilePath != null)
                args += $"--instruction-file-path \"{Normalize(options.InstructionFilePath)}\" ";

            if (ignoreGlobs is { Count: > 0 })
            {
                args += $"--ignore \"{string.Join(",", ignoreGlobs)}\" ";
            }

            if (includeGlobs is { Count: > 0 })
            {
                args += $"--include \"{string.Join(",", includeGlobs)}\" ";
            }

            // ✅ Output file - use forward slashes for cross-platform compatibility
            args += $"--output \"{Normalize(outputPath)}\" ";

            // ✅ Target directory - use forward slashes
            args += $"\"{Normalize(targetDirectory)}\"";

            // Never add --no-security-check: Repomix's secret scan stays on.

            logger.LogDebug($"Built args: {args}");
            return args.Trim();
        }

        private const int MaxSafeArgumentLength = 6000;

        /// <summary>Globs from the config's lists plus the target folder's own <c>.vtignore</c>; skipped patterns are logged.</summary>
        internal static IReadOnlyList<string> BuildIgnore(string targetDirectory, VectorStoreConfig? config)
        {
            var vtIgnore = Path.Combine(targetDirectory, VtIgnore.FileName);
            var lines = File.Exists(vtIgnore) ? File.ReadAllLines(vtIgnore) : [];
            var result = RepomixIgnoreBuilder.Build(
                config?.ExcludedFolders ?? [],
                config?.ExcludedFiles ?? [],
                lines);
            foreach (var skipped in result.Skipped)
            {
                logger.LogWarning($"Repomix ignore skipped: {skipped}");
            }

            logger.LogInformation($"Repomix --ignore: {result.Globs.Count} globs, {string.Join(",", result.Globs).Length} chars");
            return result.Globs;
        }

        /// <summary>
        /// The warning shown when include patterns were skipped, or null when all were applied.
        /// </summary>
        internal static string? IncludeWarning(RepomixIncludeResult include)
        {
            if (include.Skipped.Count == 0)
                return null;

            var note = include.Globs.Count == 0
                ? "\n\nNo pattern could be applied: Repomix exports every file that is not ignored."
                : "";
            return $"Include list not fully applied to Repomix:\n{string.Join("\n", include.Skipped)}{note}";
        }

        /// <summary>
        /// Include globs of the profile's include list. Only when the options carry no include list of their own
        /// (the handoff always sets one, so it never gets the profile list on top). Skipped patterns are logged.
        /// </summary>
        internal static RepomixIncludeResult BuildIncludeGlobs(VectorStoreConfig? config, RepomixOptions options)
        {
            if (options.Include is not null)
            {
                return new RepomixIncludeResult([], []);
            }

            var result = RepomixIncludeBuilder.Build(config?.IncludedFiles ?? []);
            foreach (var skipped in result.Skipped)
            {
                logger.LogWarning($"Repomix include skipped: {skipped}");
            }

            logger.LogInformation($"Repomix --include: {result.Globs.Count} globs");
            return result;
        }

        private static string Normalize(string path) => path.Replace("\\", "/");

        private static readonly System.Text.RegularExpressions.Regex AnsiRegex =
            new(@"\x1B\[[0-9;]*[A-Za-z]", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex TotalTokensRegex =
            new(@"Total Tokens:\s*(\d+(?:[.,]\d+|[ \t\u0080-\uFFFF]{1,3}\d+)*)", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Reads "Total Tokens: N" from Repomix stdout (ANSI colours stripped, thousands separators dropped).
        /// Repomix prints a no-break space as separator; ProcessRunner decodes stdout with the console code page,
        /// so it may arrive as mojibake (1-3 non-ASCII characters): any such run between digit groups is a separator.
        /// Returns null when the line is missing or unparsable; never throws.
        /// </summary>
        internal static int? ParseTotalTokens(string? stdout)
        {
            if (string.IsNullOrWhiteSpace(stdout)) return null;

            var clean = AnsiRegex.Replace(stdout, "");
            var match = TotalTokensRegex.Match(clean);
            if (!match.Success) return null;

            var digits = new string(match.Groups[1].Value.Where(char.IsDigit).ToArray());
            return int.TryParse(digits, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
        }

        /// <summary>
        /// Shows installation help dialog to the user.
        /// </summary>
        private void ShowInstallationHelp()
        {
            var msg =
                "Repomix was not found.\n\n" +
                "Options:\n" +
                "1) NPX (recommended): ensure Node.js 18+ is installed, then run via 'npx repomix'.\n" +
                "2) Global: 'npm install -g repomix' then 'repomix --version'.\n" +
                "3) macOS/Linux: 'brew install repomix'.\n\n" +
                "Troubleshooting: verify 'npx --version' or 'repomix --version' in a new terminal, and ensure PATH is updated.";
            userInterface.ShowMessage(msg, "Repomix Not Found", MessageType.Warning);
        }
    }
}