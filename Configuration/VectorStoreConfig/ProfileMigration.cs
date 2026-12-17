namespace VecTool.Configuration
{
    /// <summary>Profile file migration: schema 1 (lists = snapshot of the global list) to schema 2 (lists = extras only).</summary>
    public static class ProfileMigration
    {
        public const int CurrentSchemaVersion = 2;

        /// <summary>
        /// For every profile with <c>SchemaVersion &lt; 2</c>: removes list entries equal (trimmed, case-insensitive) to a
        /// global entry, clears the presets and sets <c>SchemaVersion = 2</c>. Entries that are not global stay as extras.
        /// </summary>
        /// <returns><c>true</c> when at least one profile was migrated (the caller backs up the file and saves).</returns>
        public static bool Migrate(Dictionary<string, VectorStoreConfig> all, VectorStoreConfig global)
        {
            var globalFiles = ToSet(global.ExcludedFiles);
            var globalFolders = ToSet(global.ExcludedFolders);

            var changed = false;
            foreach (var profile in all.Values)
            {
                if (profile.SchemaVersion >= CurrentSchemaVersion)
                {
                    continue;
                }

                profile.ExcludedFiles = profile.ExcludedFiles.Where(e => !IsIn(globalFiles, e)).ToList();
                profile.ExcludedFolders = profile.ExcludedFolders.Where(e => !IsIn(globalFolders, e)).ToList();
                profile.Presets = [];
                profile.SchemaVersion = CurrentSchemaVersion;
                changed = true;
            }

            return changed;
        }

        private static HashSet<string> ToSet(IEnumerable<string> entries) =>
            new(entries.Select(ExclusionPatterns.Normalize).OfType<string>(), ExclusionPatterns.Comparer);

        private static bool IsIn(HashSet<string> set, string entry) =>
            ExclusionPatterns.Normalize(entry) is { } pattern && set.Contains(pattern);
    }
}
