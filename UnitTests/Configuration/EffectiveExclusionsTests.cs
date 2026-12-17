using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class EffectiveExclusionsTests
    {
        private static EffectiveExclusions Create(IPresetStore store) =>
            new(store, () => new VectorStoreConfig { ExcludedFolders = [".git"], ExcludedFiles = ["*.log"] });

        [Test]
        public void ApplyTo_ReturnsCloneWithEffectiveListsAndLeavesTheProfileUntouched()
        {
            var store = Substitute.For<IPresetStore>();
            string? warning;
            store.TryLoad("dotnet", out warning).Returns(new ExclusionPreset("dotnet", 1, ["*.user"], ["obj"], []));
            var profile = new VectorStoreConfig
            {
                FolderPaths = [@"C:\p"], Presets = ["dotnet"], ExcludedFolders = ["old-docs"], SchemaVersion = 2,
            };

            var applied = Create(store).ApplyTo(profile);

            applied.ShouldNotBeSameAs(profile);
            applied.ExcludedFolders.ShouldBe([".git", "obj", "old-docs"]);
            applied.ExcludedFiles.ShouldBe(["*.log", "*.user"]);
            applied.FolderPaths.ShouldBe([@"C:\p"]);
            profile.ExcludedFolders.ShouldBe(["old-docs"]);
            profile.ExcludedFiles.ShouldBeEmpty();
        }

        [Test]
        public void Resolve_BlankAndDuplicatePresetNames_AreIgnoredAndLoadedOnce()
        {
            var store = Substitute.For<IPresetStore>();

            Create(store).Resolve(new VectorStoreConfig { Presets = ["", "  ", "node", "NODE"] });

            store.Received(1).TryLoad(Arg.Any<string>(), out Arg.Any<string?>());
        }
    }
}
