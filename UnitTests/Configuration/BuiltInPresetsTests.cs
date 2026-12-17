using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    /// <summary>The preset files shipped with Studio must load through the real store.</summary>
    [TestFixture]
    public class BuiltInPresetsTests
    {
        private static readonly string[] Names = ["dotnet", "kotlin", "flutter", "node", "python"];

        private static string SourceFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VecTool.sln")))
            {
                dir = dir.Parent;
            }

            dir.ShouldNotBeNull("VecTool.sln not found above the test output folder");
            return Path.Combine(dir.FullName, "VecTool.Studio", "Presets");
        }

        [TestCaseSource(nameof(Names))]
        public void BuiltInPreset_LoadsWithVersionOneAndMarkers(string name)
        {
            var user = Path.Combine(Path.GetTempPath(), $"BuiltInPresets-{Guid.NewGuid():N}");
            try
            {
                var store = new FilePresetStore(user, SourceFolder());
                store.SeedBuiltIns();

                var preset = store.TryLoad(name, out var warning);

                warning.ShouldBeNull();
                preset.ShouldNotBeNull();
                preset.Version.ShouldBe(1);
                preset.Markers.ShouldNotBeEmpty();
                preset.ExcludedFolders.ShouldNotBeEmpty();
            }
            finally
            {
                if (Directory.Exists(user))
                {
                    Directory.Delete(user, true);
                }
            }
        }

        [Test]
        public void BuiltInFolder_HoldsExactlyTheFivePresets() =>
            Directory.GetFiles(SourceFolder(), "*.json").Select(Path.GetFileNameWithoutExtension)
                .Order().ShouldBe(Names.Order());
    }
}
