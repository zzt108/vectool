namespace VecTool.Handlers
{
    /// <summary>Repomix ignore globs plus the patterns that could not be expressed, each with its reason.</summary>
    public sealed record RepomixIgnoreResult(IReadOnlyList<string> Globs, IReadOnlyList<string> Skipped);

    /// <summary>
    /// Translates VecTool exclusion lists and simple <c>.vtignore</c> lines into Repomix <c>--ignore</c> globs.
    /// Patterns Repomix cannot express (or that would break the comma-joined argument) are skipped with a reason.
    /// </summary>
    public static class RepomixIgnoreBuilder
    {
        public static RepomixIgnoreResult Build(
            IEnumerable<string> excludedFolders,
            IEnumerable<string> excludedFiles,
            IEnumerable<string>? vtIgnoreLines = null)
        {
            var globs = new List<string>();
            var skipped = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(string glob)
            {
                if (seen.Add(glob))
                {
                    globs.Add(glob);
                }
            }

            foreach (var raw in excludedFolders)
            {
                var folder = raw.Trim().Trim('/', '\\');
                if (!Accept(raw, folder, skipped))
                {
                    continue;
                }

                Add($"**/{folder}/**");
            }

            foreach (var raw in excludedFiles)
            {
                var file = raw.Trim();
                if (!Accept(raw, file, skipped) || IsGitignoreFile(file))
                {
                    continue;
                }

                Add($"**/{file}");
            }

            foreach (var raw in vtIgnoreLines ?? [])
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                if (line[0] == '!')
                {
                    skipped.Add($"{line}: negation is not supported by Repomix");
                    continue;
                }

                if (!Accept(raw, line, skipped))
                {
                    continue;
                }

                var anchored = line[0] == '/';
                var body = line.TrimStart('/');
                var isFolder = body.EndsWith('/');
                body = body.TrimEnd('/');
                if (!isFolder && IsGitignoreFile(body))
                {
                    continue;
                }

                if (body.Length == 0)
                {
                    skipped.Add($"{line}: empty pattern");
                    continue;
                }

                // gitignore: a slash at the start or in the middle anchors the pattern to the folder root.
                var prefix = anchored || body.Contains('/') ? "" : "**/";
                if (isFolder)
                {
                    Add($"{prefix}{body}/**");
                    continue;
                }

                // Without a trailing slash gitignore matches a file or a folder of that name; a wildcard line
                // keeps one glob (as before), a literal name gets both forms.
                Add(prefix + body);
                if (!body.Contains('*') && !body.Contains('?'))
                {
                    Add($"{prefix}{body}/**");
                }
            }

            return new RepomixIgnoreResult(globs, skipped);
        }

        /// <summary>
        /// True for a pattern that names the <c>.gitignore</c> file. It must never become a <c>--ignore</c> glob:
        /// Repomix 1.8.0 then stops reading .gitignore and packs every gitignored file (build output, test results).
        /// The Markdown traverser leaves the file out itself; in a Repomix pack it just stays in.
        /// </summary>
        private static bool IsGitignoreFile(string pattern) =>
            string.Equals(pattern.TrimStart('/'), ".gitignore", StringComparison.OrdinalIgnoreCase);

        /// <summary>Shared accept rules of the ignore and include builders; <paramref name="argument"/> names the Repomix option in the reasons.</summary>
        internal static bool Accept(string raw, string pattern, List<string> skipped, string argument = "--ignore")
        {
            if (pattern.Length == 0)
            {
                return false;
            }

            if (pattern.EndsWith('.'))
            {
                skipped.Add($"{raw.Trim()}: pattern ending in '.' cannot be expressed as a glob");
                return false;
            }

            if (pattern.Contains('"'))
            {
                skipped.Add($"{raw.Trim()}: contains '\"' which would break the quoted {argument} argument");
                return false;
            }

            if (pattern.Contains(','))
            {
                skipped.Add($"{raw.Trim()}: contains ',' which separates the {argument} list");
                return false;
            }

            return true;
        }
    }
}
