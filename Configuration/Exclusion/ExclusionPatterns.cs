namespace VecTool.Configuration
{
    /// <summary>The one rule for comparing exclusion entries: trimmed, blank means none, case-insensitive.</summary>
    public static class ExclusionPatterns
    {
        public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

        /// <summary>The trimmed pattern, or <c>null</c> when the input is null or blank.</summary>
        public static string? Normalize(string? raw)
        {
            var trimmed = raw?.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }
    }
}
