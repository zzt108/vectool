using NSubstitute;
using VecTool.Configuration;

namespace VecTool.Studio.Tests;

/// <summary>The real resolver over a preset store without presets and an empty global list.</summary>
internal static class TestExclusions
{
    public static IEffectiveExclusions Real() =>
        new EffectiveExclusions(Substitute.For<IPresetStore>(), () => new VectorStoreConfig());

    /// <summary>Returns the profile itself, so tests can compare configs by reference; the merge is covered by the Exclusions rules.</summary>
    public static IEffectiveExclusions Identity()
    {
        var effective = Substitute.For<IEffectiveExclusions>();
        effective.ApplyTo(Arg.Any<VectorStoreConfig>()).Returns(ci => ci.Arg<VectorStoreConfig>());
        effective.ApplyTo(Arg.Any<VectorStoreConfig>(), Arg.Any<EffectiveExclusionSet>()).Returns(ci => ci.Arg<VectorStoreConfig>());
        effective.Resolve(Arg.Any<VectorStoreConfig>()).Returns(new EffectiveExclusionSet([], [], []));
        return effective;
    }
}
