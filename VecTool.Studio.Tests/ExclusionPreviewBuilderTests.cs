using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Studio.ViewModels.Settings;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ExclusionPreviewBuilderTests
{
    private static EffectiveExclusionSet Set() => new(
        [new EffectiveEntry("*.log", ExclusionLayer.Global), new EffectiveEntry("docs", ExclusionLayer.Profile)],
        [new EffectiveEntry("obj", ExclusionLayer.Preset, "dotnet"), new EffectiveEntry("out", ExclusionLayer.Profile)],
        []);

    [Test]
    public void Build_ListsFoldersBeforeFilesWithSourceText()
    {
        var rows = ExclusionPreviewBuilder.Build(Set(), new VectorStoreConfig());

        rows.Select(r => (r.Kind, r.Pattern, r.Source)).ShouldBe(
        [
            ("folder", "obj", "preset: dotnet"),
            ("folder", "out", "profile"),
            ("file", "*.log", "global"),
            ("file", "docs", "profile"),
        ]);
    }

    [Test]
    public void Build_NotesAnExtraThatAHigherLayerAlreadyCovers()
    {
        var edit = new VectorStoreConfig { ExcludedFolders = ["OBJ", "out"] };

        var rows = ExclusionPreviewBuilder.Build(Set(), edit);

        rows.Single(r => r.Pattern == "obj").Note.ShouldBe("already in preset: dotnet");
        rows.Single(r => r.Pattern == "out").Note.ShouldBeNull();
    }

    [TestCase("OBJ", "obj")]
    [TestCase("folder", "obj,out")]
    [TestCase(" preset: dot ", "obj")]
    [TestCase("", "obj,out,*.log,docs")]
    [TestCase("zzz", "")]
    public void Filter_MatchesPatternKindOrSourceIgnoringCase(string filter, string expected)
    {
        var rows = ExclusionPreviewBuilder.Build(Set(), new VectorStoreConfig());

        string.Join(",", ExclusionPreviewBuilder.Filter(rows, filter).Select(r => r.Pattern)).ShouldBe(expected);
    }

    [TestCase(12, 12, "12 entries")]
    [TestCase(3, 12, "3 of 12 entries")]
    public void Summary_ShowsTheHiddenCountOnlyWhenFiltered(int shown, int total, string expected) =>
        ExclusionPreviewBuilder.Summary(shown, total).ShouldBe(expected);
}
