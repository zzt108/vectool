using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class VectorStoreConfigPersistenceTests
    {
        private string _tempBase = null!;

        [SetUp]
        public void Setup() => _tempBase = Path.Combine(Path.GetTempPath(), $"VsPersist-{Guid.NewGuid():N}");

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempBase))
            {
                Directory.Delete(_tempBase, true);
            }
        }

        [Test]
        public void SaveAllOrThrow_MissingFolder_CreatesFolderAndWritesFile()
        {
            var path = Path.Combine(_tempBase, "sub", "stores.json");
            var configs = new Dictionary<string, VectorStoreConfig> { ["A"] = new VectorStoreConfig() };

            VectorStoreConfig.SaveAllOrThrow(configs, path);

            File.Exists(path).ShouldBeTrue();
            VectorStoreConfig.LoadAll(path).Keys.ShouldBe(new[] { "A" });
        }

        [Test]
        public void SaveAllOrThrow_Unwritable_Throws()
        {
            Directory.CreateDirectory(_tempBase);
            // a directory where the file should be -> WriteAllText fails
            var path = Path.Combine(_tempBase, "dir.json");
            Directory.CreateDirectory(path);

            Should.Throw<UnauthorizedAccessException>(() => VectorStoreConfig.SaveAllOrThrow(new(), path));
        }

        // ---- Profile.WatchedFolders

        [Test]
        public void WatchedFolders_RoundTrip_KeepsTheList()
        {
            var path = Path.Combine(_tempBase, "stores.json");
            var configs = new Dictionary<string, VectorStoreConfig>
            {
                ["A"] = new VectorStoreConfig { WatchedFolders = new List<string> { @"C:\w1", @"C:\w2" } },
            };

            VectorStoreConfig.SaveAllOrThrow(configs, path);

            VectorStoreConfig.LoadAll(path)["A"].WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        }

        [TestCase("""{ "A": { "FolderPaths": [] } }""")]
        [TestCase("""{ "A": { "WatchedFolders": null } }""")]
        public void WatchedFolders_MissingOrNullInJson_EmptyList(string json)
        {
            Directory.CreateDirectory(_tempBase);
            var path = Path.Combine(_tempBase, "stores.json");
            File.WriteAllText(path, json);

            VectorStoreConfig.LoadAll(path)["A"].WatchedFolders.ShouldBeEmpty();
        }

        [Test]
        public void WatchedFolders_Clone_CopiesIntoAnotherList()
        {
            var config = new VectorStoreConfig { WatchedFolders = new List<string> { @"C:\w" } };

            var clone = config.Clone();

            clone.WatchedFolders.ShouldBe(new[] { @"C:\w" });
            clone.WatchedFolders.ShouldNotBeSameAs(config.WatchedFolders);
        }

        // ---- Profile.Presets / SchemaVersion

        [TestCase("""{ "A": { "FolderPaths": [] } }""")]
        [TestCase("""{ "A": { "Presets": null } }""")]
        public void PresetsAndSchemaVersion_MissingInJson_EmptyPresetsAndVersion1(string json)
        {
            Directory.CreateDirectory(_tempBase);
            var path = Path.Combine(_tempBase, "stores.json");
            File.WriteAllText(path, json);

            var loaded = VectorStoreConfig.LoadAll(path)["A"];

            loaded.Presets.ShouldBeEmpty();
            loaded.SchemaVersion.ShouldBe(1);
        }

        [Test]
        public void PresetsAndSchemaVersion_RoundTrip_KeepsBoth()
        {
            var path = Path.Combine(_tempBase, "stores.json");
            var configs = new Dictionary<string, VectorStoreConfig>
            {
                ["A"] = new VectorStoreConfig { Presets = new List<string> { "dotnet", "node" }, SchemaVersion = 2 },
            };

            VectorStoreConfig.SaveAllOrThrow(configs, path);

            var loaded = VectorStoreConfig.LoadAll(path)["A"];
            loaded.Presets.ShouldBe(new[] { "dotnet", "node" });
            loaded.SchemaVersion.ShouldBe(2);
        }

        [Test]
        public void PresetsAndSchemaVersion_Clone_CopiesBothIntoAnotherList()
        {
            var config = new VectorStoreConfig { Presets = new List<string> { "dotnet" }, SchemaVersion = 2 };

            var clone = config.Clone();

            clone.Presets.ShouldBe(new[] { "dotnet" });
            clone.Presets.ShouldNotBeSameAs(config.Presets);
            clone.SchemaVersion.ShouldBe(2);
        }

        [Test]
        public void CreateEmptyProfile_NoExtrasNoPresets_SchemaVersion2()
        {
            var profile = VectorStoreConfig.CreateEmptyProfile();

            profile.ExcludedFiles.ShouldBeEmpty();
            profile.ExcludedFolders.ShouldBeEmpty();
            profile.Presets.ShouldBeEmpty();
            profile.SchemaVersion.ShouldBe(2);
        }

        // ---- Profile.IncludedFiles / TestSolution (S3b)

        private VectorStoreConfig LoadFromJson(string profileJson)
        {
            var path = Path.Combine(_tempBase, "stores.json");
            Directory.CreateDirectory(_tempBase);
            File.WriteAllText(path, "{ \"A\": " + profileJson + " }");
            return VectorStoreConfig.LoadAll(path)["A"];
        }

        [Test]
        public void IncludeAndTestSolution_FieldsMissing_DefaultToEmptyAndNull()
        {
            var profile = LoadFromJson("{ \"FolderPaths\": [] }");

            profile.IncludedFiles.ShouldBeEmpty();
            profile.TestSolution.ShouldBeNull();
        }

        [Test]
        public void IncludeAndTestSolution_ExplicitNulls_AreSafe()
        {
            var profile = LoadFromJson("{ \"IncludedFiles\": null, \"TestSolution\": null }");

            profile.IncludedFiles.ShouldBeEmpty();
            profile.TestSolution.ShouldBeNull();
        }

        [Test]
        public void IncludeAndTestSolution_Filled_RoundTrips()
        {
            var path = Path.Combine(_tempBase, "stores.json");
            var configs = new Dictionary<string, VectorStoreConfig>
            {
                ["A"] = new VectorStoreConfig
                {
                    IncludedFiles = new List<string> { "*.cs", "README.md" },
                    TestSolution = @"C:\r\a.slnx",
                },
            };

            VectorStoreConfig.SaveAllOrThrow(configs, path);

            var loaded = VectorStoreConfig.LoadAll(path)["A"];
            loaded.IncludedFiles.ShouldBe(new[] { "*.cs", "README.md" });
            loaded.TestSolution.ShouldBe(@"C:\r\a.slnx");
        }

        [Test]
        public void Clone_CopiesIncludeListAndTestSolution()
        {
            var original = new VectorStoreConfig { IncludedFiles = new List<string> { "*.cs" }, TestSolution = @"C:\r\b.sln" };

            var clone = original.Clone();
            original.IncludedFiles.Add("*.md");

            clone.IncludedFiles.ShouldBe(new[] { "*.cs" });
            clone.TestSolution.ShouldBe(@"C:\r\b.sln");
        }

        [Test]
        public void ResolveConfigPath_Precedence_ExplicitThenConfiguredThenDefault()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            VectorStoreConfig.ResolveConfigPath(@"C:\x.json", @"%APPDATA%\y.json").ShouldBe(@"C:\x.json");
            VectorStoreConfig.ResolveConfigPath(null, @"%APPDATA%\y.json").ShouldBe(appData + @"\y.json");
            VectorStoreConfig.ResolveConfigPath(null, null).ShouldEndWith("vectorStoreFolders.json");
            VectorStoreConfig.ResolveConfigPath(null, "  ").ShouldEndWith("vectorStoreFolders.json");
        }
    }
}
