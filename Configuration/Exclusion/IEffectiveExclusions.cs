namespace VecTool.Configuration
{
    /// <summary>The layer an effective pattern comes from.</summary>
    public enum ExclusionLayer
    {
        Global,
        Preset,
        Profile,
    }

    /// <summary>One effective pattern and the layer it came from (<see cref="PresetName"/> is set for <see cref="ExclusionLayer.Preset"/>).</summary>
    public sealed record EffectiveEntry(string Pattern, ExclusionLayer Layer, string? PresetName = null)
    {
        /// <summary>Source text: <c>global</c>, <c>preset:&lt;name&gt;</c> or <c>profile</c>.</summary>
        public string Source => Layer switch
        {
            ExclusionLayer.Global => "global",
            ExclusionLayer.Preset => $"preset:{PresetName}",
            _ => "profile",
        };
    }

    /// <summary>The union of all exclusion layers for one profile, with per-entry source and warnings.</summary>
    public sealed record EffectiveExclusionSet(
        IReadOnlyList<EffectiveEntry> Files,
        IReadOnlyList<EffectiveEntry> Folders,
        IReadOnlyList<string> Warnings);

    public interface IEffectiveExclusions
    {
        EffectiveExclusionSet Resolve(VectorStoreConfig profile);

        /// <summary>A clone of the profile whose lists are the effective patterns.</summary>
        VectorStoreConfig ApplyTo(VectorStoreConfig profile);

        /// <summary>Like <see cref="ApplyTo(VectorStoreConfig)"/> but from a set already resolved for <paramref name="profile"/> (one resolve per export).</summary>
        VectorStoreConfig ApplyTo(VectorStoreConfig profile, EffectiveExclusionSet resolved);
    }
}
