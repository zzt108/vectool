// File: Tests/RecentFiles/FileRecentFilesStoreTests.cs
using NUnit.Framework;
using Shouldly;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;

namespace Tests.RecentFiles
{
    [TestFixture]
    public class FileRecentFilesStoreTests
    {
        private string _root = default!;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "VecTool_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                try { Directory.Delete(_root, true); } catch { /* ignore */ }
            }
        }

        [Test]
        public void Read_When_Not_Exists_Should_Return_Null()
        {
            var cfg = new RecentFilesConfig(10, 15, _root);
            var store = new FileRecentFilesStore(cfg);
            store.Read().ShouldBeNull();
        }

        [Test]
        public void Write_Then_Read_Should_RoundTrip()
        {
            var cfg = new RecentFilesConfig(10, 15, _root);
            var store = new FileRecentFilesStore(cfg);
            var json = "[{\"filePath\":\"c:/x.txt\",\"generatedAt\":\"2025-09-27T00:00:00Z\",\"fileType\":0,\"sourceFolders\":[],\"fileSizeBytes\":1}]";

            store.Write(json);
            var read = store.Read();

            read.ShouldNotBeNull();
            read.ShouldBe(json);
        }

        [Test]
        public void Write_Over_Existing_File_Should_Keep_Only_New_Content_And_No_Temp_File()
        {
            var cfg = new RecentFilesConfig(10, 15, _root);
            var store = new FileRecentFilesStore(cfg);

            store.Write("[\"old content that is longer than the new one\"]");
            store.Write("[]");

            store.Read().ShouldBe("[]");
            Directory.GetFiles(_root, "*.tmp").ShouldBeEmpty();
        }

        [Test]
        public void Write_When_It_Fails_Should_Throw_And_Keep_The_Old_File()
        {
            var cfg = new RecentFilesConfig(10, 15, _root);
            var store = new FileRecentFilesStore(cfg);
            store.Write("[\"old\"]");

            // A directory at the temp file's path makes the write fail before the target is touched.
            Directory.CreateDirectory($"{cfg.StorageFilePath}.{Environment.ProcessId}.tmp");

            Should.Throw<IOException>(() => store.Write("[\"new\"]"));
            store.Read().ShouldBe("[\"old\"]");
        }
    }
}
