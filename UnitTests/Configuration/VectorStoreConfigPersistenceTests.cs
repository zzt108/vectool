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

            Should.Throw<Exception>(() => VectorStoreConfig.SaveAllOrThrow(new(), path));
        }
    }
}
