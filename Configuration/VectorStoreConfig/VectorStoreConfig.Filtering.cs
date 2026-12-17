using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace VecTool.Configuration
{
    /// <summary>
    /// Filtering operations for VectorStoreConfig (exclusion rules).
    /// </summary>
    public partial class VectorStoreConfig
    {
        private static string WildcardToRegex(string pattern, bool forFolder)
        {
            // Handle 'no extension' intent: '*.' should match names without any dot
            if (string.Equals(pattern, "*.", StringComparison.Ordinal))
                return "^[^.]+$"; // no '.' anywhere => no extension [attached_file:2]

            // Escape regex, then restore wildcards
            var escaped = Regex.Escape(pattern)
                .Replace("\\*", ".*")
                .Replace("\\?", "."); // support single-char wildcard [attached_file:2]

            // Folder/file names should match the whole string
            return $"^{escaped}$"; // anchor to avoid substring matches [attached_file:2]
        }

        /// <summary>
        /// Check if a file should be excluded based on patterns.
        /// </summary>
        public bool IsFileExcluded(string fileName)
        {
            var nameOnly = Path.GetFileName(fileName) ?? fileName; // robust matching [attached_file:2]
            var pattern = FirstMatch(ExcludedFiles, nameOnly);
            if (pattern is null)
                return false;
            logger.LogTrace($"File {nameOnly} excluded by pattern {pattern}");
            return true;
        }

        /// <summary>
        /// Check if a file passes the include list. Null or blank entries are ignored;
        /// no usable entry means every file is included.
        /// </summary>
        public bool IsFileIncluded(string fileName)
        {
            var usable = IncludedFiles.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList();
            if (usable.Count == 0)
                return true;
            var nameOnly = Path.GetFileName(fileName) ?? fileName;
            return FirstMatch(usable, nameOnly) is not null;
        }

        /// <summary>The first pattern that matches the file name (case-insensitive), or null.</summary>
        private static string? FirstMatch(IEnumerable<string> patterns, string nameOnly)
        {
            foreach (var pattern in patterns)
            {
                if (pattern is null)
                    continue;

                // Fast path for '*.' using API semantics
                if (string.Equals(pattern, "*.", StringComparison.Ordinal))
                {
                    if (!Path.HasExtension(nameOnly))
                        return pattern;
                    continue;
                }

                string regexPattern = WildcardToRegex(pattern, forFolder: false);
                if (Regex.IsMatch(nameOnly, regexPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    return pattern;
            }
            return null;
        }

        /// <summary>
        /// Check if a folder should be excluded.
        /// </summary>
        public bool IsFolderExcluded(string folderName)
        {
            var nameOnly = folderName; // already a folder segment; adjust if full path is passed [attached_file:2]
            foreach (var pattern in ExcludedFolders)
            {
                var patternNormalized = pattern;
                if (pattern.EndsWith("/", StringComparison.Ordinal))
                    patternNormalized = pattern.Substring(0, pattern.Length - 1);
                string regexPattern = WildcardToRegex(patternNormalized, forFolder: true);
                if (Regex.IsMatch(nameOnly, regexPattern, RegexOptions.IgnoreCase))
                {
                    logger.LogTrace($"Folder {nameOnly} excluded by pattern {pattern}");
                    return true;
                }
            }
            return false;
        }
    }
}