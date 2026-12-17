namespace VecTool.Configuration
{
    /// <summary>
    /// Union of the global list, the profile's presets (in profile order) and the profile's extras.
    /// Entries are trimmed; the first source wins for a case-insensitive duplicate. Presets are read from the
    /// store on every call. No shared mutable state.
    /// </summary>
    public sealed class EffectiveExclusions : IEffectiveExclusions
    {
        private readonly IPresetStore _presets;
        private readonly Func<VectorStoreConfig> _global;

        public EffectiveExclusions(IPresetStore presets, Func<VectorStoreConfig>? global = null)
        {
            _presets = presets;
            _global = global ?? VectorStoreConfig.FromAppConfig;
        }

        public EffectiveExclusionSet Resolve(VectorStoreConfig profile)
        {
            var files = new Layered();
            var folders = new Layered();
            var warnings = new List<string>();

            var global = _global();
            files.Add(global.ExcludedFiles, ExclusionLayer.Global);
            folders.Add(global.ExcludedFolders, ExclusionLayer.Global);

            var seen = new HashSet<string>(ExclusionPatterns.Comparer);
            foreach (var raw in profile.Presets)
            {
                var name = ExclusionPatterns.Normalize(raw);
                if (name is null || !seen.Add(name))
                {
                    continue;
                }

                var preset = _presets.TryLoad(name, out var warning);
                if (preset is null)
                {
                    if (warning is not null)
                    {
                        warnings.Add(warning);
                    }

                    continue;
                }

                files.Add(preset.ExcludedFiles, ExclusionLayer.Preset, name);
                folders.Add(preset.ExcludedFolders, ExclusionLayer.Preset, name);
            }

            files.Add(profile.ExcludedFiles, ExclusionLayer.Profile);
            folders.Add(profile.ExcludedFolders, ExclusionLayer.Profile);

            return new EffectiveExclusionSet(files.Entries, folders.Entries, warnings);
        }

        public VectorStoreConfig ApplyTo(VectorStoreConfig profile) => ApplyTo(profile, Resolve(profile));

        public VectorStoreConfig ApplyTo(VectorStoreConfig profile, EffectiveExclusionSet set)
        {
            var clone = profile.Clone();
            clone.ExcludedFiles = set.Files.Select(e => e.Pattern).ToList();
            clone.ExcludedFolders = set.Folders.Select(e => e.Pattern).ToList();
            return clone;
        }

        private sealed class Layered
        {
            private readonly HashSet<string> _seen = new(ExclusionPatterns.Comparer);
            private readonly List<EffectiveEntry> _entries = [];

            public IReadOnlyList<EffectiveEntry> Entries => _entries;

            public void Add(IEnumerable<string>? patterns, ExclusionLayer layer, string? presetName = null)
            {
                foreach (var raw in patterns ?? [])
                {
                    var pattern = ExclusionPatterns.Normalize(raw);
                    if (pattern is not null && _seen.Add(pattern))
                    {
                        _entries.Add(new EffectiveEntry(pattern, layer, presetName));
                    }
                }
            }
        }
    }
}
