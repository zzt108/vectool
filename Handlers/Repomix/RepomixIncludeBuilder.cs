namespace VecTool.Handlers
{
    /// <summary>Repomix include globs plus the patterns that could not be expressed, each with its reason.</summary>
    public sealed record RepomixIncludeResult(IReadOnlyList<string> Globs, IReadOnlyList<string> Skipped);

    /// <summary>
    /// Translates a profile's include list (file-name patterns such as <c>*.cs</c>) into Repomix <c>--include</c> globs
    /// (<c>**/*.cs</c>). Patterns Repomix cannot express are skipped with a reason; blank entries are ignored.
    /// </summary>
    public static class RepomixIncludeBuilder
    {
        public static RepomixIncludeResult Build(IEnumerable<string?> patterns)
        {
            var globs = new List<string>();
            var skipped = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var raw in patterns)
            {
                var pattern = raw?.Trim() ?? "";
                if (pattern.Length == 0)
                {
                    continue;
                }

                if (!RepomixIgnoreBuilder.Accept(raw!, pattern, skipped, "--include"))
                {
                    continue;
                }

                if (pattern.Contains('/') || pattern.Contains('\\'))
                {
                    skipped.Add($"{pattern}: path separators are not supported, use a file name pattern");
                    continue;
                }

                if (pattern.Contains('['))
                {
                    skipped.Add($"{pattern}: '[' character classes are not supported by Repomix");
                    continue;
                }

                if (pattern[0] == '!')
                {
                    skipped.Add($"{pattern}: negation is not supported by Repomix");
                    continue;
                }

                var glob = $"**/{pattern}";
                if (seen.Add(glob))
                {
                    globs.Add(glob);
                }
            }

            return new RepomixIncludeResult(globs, skipped);
        }
    }
}
