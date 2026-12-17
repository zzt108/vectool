namespace VecTool.Configuration
{
    /// <summary>A named, language-specific set of exclusions (one JSON file in the presets folder).</summary>
    /// <param name="Name">File name without extension.</param>
    /// <param name="Version">Preset version; a missing or non-integer value in the file counts as 0.</param>
    /// <param name="Markers">File globs whose presence in a project folder suggests this preset.</param>
    public sealed record ExclusionPreset(
        string Name,
        int Version,
        IReadOnlyList<string> ExcludedFiles,
        IReadOnlyList<string> ExcludedFolders,
        IReadOnlyList<string> Markers);
}
