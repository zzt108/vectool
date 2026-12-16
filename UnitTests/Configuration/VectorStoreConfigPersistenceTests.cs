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
