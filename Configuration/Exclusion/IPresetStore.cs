namespace VecTool.Configuration
{
    /// <summary>The user's exclusion presets (read from disk on every call, never cached).</summary>
    public interface IPresetStore
    {
        /// <summary>Names of all preset files in the user folder, sorted; an unreadable file is listed too (and logged).</summary>
        IReadOnlyList<string> Names();

        /// <summary>Loads a preset; missing, invalid or badly named → null and a warning.</summary>
        ExclusionPreset? TryLoad(string name, out string? warning);

        /// <summary>Copies each built-in preset that has no user file yet; existing files are never touched.</summary>
        void SeedBuiltIns();

        /// <summary>Names of user presets whose built-in version is higher.</summary>
        IReadOnlyList<string> UpdatesAvailable();

        /// <summary>Replaces the user file with the built-in one after backing it up as <c>&lt;name&gt;.json.bak-&lt;timestamp&gt;</c>; no user file → plain seed.</summary>
        void Update(string name);
    }
}
