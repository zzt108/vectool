using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class FilePresetStoreTests
    {
        private string _root = null!;
        private string _user = null!;
        private string _builtIn = null!;

        [SetUp]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), $"PresetStore-{Guid.NewGuid():N}");
            _user = Path.Combine(_root, "user");
            _builtIn = Path.Combine(_root, "builtin");
            Directory.CreateDirectory(_user);
            Directory.CreateDirectory(_builtIn);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        private FilePresetStore Store(Func<DateTime>? now = null) => new(_user, _builtIn, now);

        [TestCase(@"..\x")]
        [TestCase("a/b")]
        [TestCase("..")]
        [TestCase("  ")]
        public void TryLoad_BadName_NullAndWarning(string name)
        {
            var preset = Store().TryLoad(name, out var warning);

            preset.ShouldBeNull();
            warning.ShouldNotBeNull();
        }

        [Test]
        public void TryLoad_InvalidJson_NullAndWarningNamesTheFile()
        {
            File.WriteAllText(Path.Combine(_user, "bad.json"), "{ not json");

            var preset = Store().TryLoad("bad", out var warning);

            preset.ShouldBeNull();
            warning.ShouldNotBeNull().ShouldContain("bad.json");
        }

        [Test]
        public void TryLoad_MissingFile_NullAndNotFoundWarning()
        {
            Store().TryLoad("kotlin", out var warning).ShouldBeNull();

            warning.ShouldBe("Preset 'kotlin' not found.");
        }

        [TestCase("""{ "excludedFolders": ["obj"] }""")]
        [TestCase("""{ "version": "2", "excludedFolders": ["obj"] }""")]
        [TestCase("""{ "version": 1.5, "excludedFolders": ["obj"] }""")]
        public void TryLoad_MissingOrNonIntegerVersion_VersionZero(string json)
        {
            File.WriteAllText(Path.Combine(_user, "p.json"), json);

            var preset = Store().TryLoad("p", out var warning);

            warning.ShouldBeNull();
            preset.ShouldNotBeNull().Version.ShouldBe(0);
            preset.ExcludedFolders.ShouldBe(new[] { "obj" });
        }

        [Test]
        public void TryLoad_NoCache_SeesAnEditOnTheNextCall()
        {
            var path = Path.Combine(_user, "p.json");
            File.WriteAllText(path, """{ "version": 1, "excludedFolders": ["a"] }""");
            var store = Store();
            store.TryLoad("p", out _)!.ExcludedFolders.ShouldBe(new[] { "a" });

            File.WriteAllText(path, """{ "version": 1, "excludedFolders": ["b"] }""");

            store.TryLoad("p", out _)!.ExcludedFolders.ShouldBe(new[] { "b" });
        }

        [Test]
        public void Names_ListsJsonFilesSortedAndIncludesAnUnreadableOne()
        {
            File.WriteAllText(Path.Combine(_user, "node.json"), """{ "version": 1 }""");
            File.WriteAllText(Path.Combine(_user, "bad.json"), "oops");
            File.WriteAllText(Path.Combine(_user, "node.json.bak-20261217-010101"), "{}");

            Store().Names().ShouldBe(new[] { "bad", "node" });
        }

        [Test]
        public void Update_NoUserFile_SeedsWithoutBackup()
        {
            File.WriteAllText(Path.Combine(_builtIn, "dotnet.json"), """{ "version": 2 }""");

            Store().Update("dotnet");

            File.Exists(Path.Combine(_user, "dotnet.json")).ShouldBeTrue();
            Directory.GetFiles(_user, "*.bak*").ShouldBeEmpty();
        }

        [Test]
        public void Update_TwiceInTheSameSecond_KeepsBothBackups()
        {
            File.WriteAllText(Path.Combine(_builtIn, "dotnet.json"), """{ "version": 2 }""");
            File.WriteAllText(Path.Combine(_user, "dotnet.json"), """{ "version": 1 }""");
            var store = Store(() => new DateTime(2026, 12, 17, 8, 0, 0));

            store.Update("dotnet");
            store.Update("dotnet");

            Directory.GetFiles(_user, "dotnet.json.bak-20261217-080000*").Length.ShouldBe(2);
        }

        [Test]
        public void Update_BadName_Throws()
        {
            Should.Throw<ArgumentException>(() => Store().Update(@"..\x"));
        }

        [Test]
        public void UpdatesAvailable_UserFileMissing_NotListed()
        {
            File.WriteAllText(Path.Combine(_builtIn, "dotnet.json"), """{ "version": 2 }""");

            Store().UpdatesAvailable().ShouldBeEmpty();
        }

        [Test]
        public void SeedBuiltIns_BuiltInFolderMissing_DoesNothing()
        {
            Directory.Delete(_builtIn);

            Should.NotThrow(() => Store().SeedBuiltIns());

            Directory.GetFiles(_user).ShouldBeEmpty();
        }

        [Test]
        public void UpdatesAvailable_BuiltInFolderMissing_Empty()
        {
            Directory.Delete(_builtIn);

            Store().UpdatesAvailable().ShouldBeEmpty();
        }

        [Test]
        public void Update_NoBuiltInPreset_Throws()
        {
            File.WriteAllText(Path.Combine(_user, "mine.json"), """{ "version": 1 }""");

            Should.Throw<FileNotFoundException>(() => Store().Update("mine"));

            File.ReadAllText(Path.Combine(_user, "mine.json")).ShouldBe("""{ "version": 1 }""");
        }

        [Test]
        public void TryLoad_TopLevelArray_NullAndWarning()
        {
            File.WriteAllText(Path.Combine(_user, "arr.json"), "[1, 2]");

            var preset = Store().TryLoad("arr", out var warning);

            preset.ShouldBeNull();
            warning.ShouldNotBeNull().ShouldContain("arr.json");
        }
    }
}
