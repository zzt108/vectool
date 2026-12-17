using System.Xml.Linq;
using DocXHandlerTests;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.RecentFiles;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class ConvertSelectedFoldersToMDTests : DocTestBase
    {
        private readonly ILogger logger = TestLogger.For<ConvertSelectedFoldersToMDTests>();

        private static VectorStoreConfig GetVectorStoreConfig(List<string> list)
        {
            return new VectorStoreConfig { FolderPaths = list };
        }

        private static XElement ShouldContainFile(XElement codebase, string fileName, string expectedContent)
        {
            var file = codebase.Elements("file")
                .Where(f => f.Attribute("path")!.Value.EndsWith(fileName))
                .ShouldHaveSingleItem();

            file.Element("content")!.Value.ShouldContain(expectedContent);
            return file;
        }

        [TearDown]
        public void Cleanup()
        {
            if (Directory.Exists(testRootPath))
            {
                Directory.Delete(testRootPath, true);
            }
        }

        [Test]
        public void ExportSelectedFoldersToMarkdown_MultipleFolders_ShouldIncludeAllInMarkdown()
        {
            string folder1 = Path.Combine(testRootPath, MarkdownFolder1Name);
            string folder2 = Path.Combine(testRootPath, MarkdownFolder2Name);
            Directory.CreateDirectory(folder1);
            Directory.CreateDirectory(folder2);

            string textFilePath1 = Path.Combine(folder1, Markdown1FileName);
            string textFilePath2 = Path.Combine(folder2, Markdown2FileName);
            File.WriteAllText(textFilePath1, ContentOfMarkdownFile1);
            File.WriteAllText(textFilePath2, ContentOfMarkdownFile2);

            string outputMarkdownPath = Path.Combine(testRootPath, "output.md");

            var mdHandler = new MDHandler(logger, null, null);
            mdHandler.ExportSelectedFolders(
                outputMarkdownPath,
                GetVectorStoreConfig(new List<string> { folder1, folder2 }));

            File.Exists(outputMarkdownPath).ShouldBeTrue();

            var codebase = XDocument.Load(outputMarkdownPath).Root!;
            codebase.Attribute("totalFiles")!.Value.ShouldBe("2");

            ShouldContainFile(codebase, Markdown1FileName, ContentOfMarkdownFile1);
            ShouldContainFile(codebase, Markdown2FileName, ContentOfMarkdownFile2);
        }

        [Test]
        public void ExportSelectedFoldersToMarkdown_WithSubfolders_ShouldIncludeAllFiles()
        {
            string mainFolder = Path.Combine(testRootPath, MarkdownMainFolderName);
            string subFolder = Path.Combine(mainFolder, MarkdownSubFolderName);
            Directory.CreateDirectory(mainFolder);
            Directory.CreateDirectory(subFolder);

            string mainFile = Path.Combine(mainFolder, MainFileName);
            string subFile = Path.Combine(subFolder, SubFileName);
            File.WriteAllText(mainFile, ContentOfMainFile);
            File.WriteAllText(subFile, ContentOfSubFile);

            string outputMarkdownPath = Path.Combine(testRootPath, "output_recursive.md");

            var mdHandler = new MDHandler(logger, null, null);
            mdHandler.ExportSelectedFolders(outputMarkdownPath, new VectorStoreConfig() { FolderPaths = new List<string> { mainFolder } });

            File.Exists(outputMarkdownPath).ShouldBeTrue();
            var codebase = XDocument.Load(outputMarkdownPath).Root!;
            codebase.Attribute("totalFiles")!.Value.ShouldBe("2");

            ShouldContainFile(codebase, MainFileName, ContentOfMainFile);
            var sub = ShouldContainFile(codebase, SubFileName, ContentOfSubFile);
            sub.Attribute("path")!.Value.ShouldContain(MarkdownSubFolderName);
        }

        [Test]
        public void ExportSelectedFoldersToMarkdown_ShouldRegisterTheFinalFileSize()
        {
            string folder = Path.Combine(testRootPath, MarkdownFolder1Name);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, Markdown1FileName), ContentOfMarkdownFile1);
            string outputMarkdownPath = Path.Combine(testRootPath, "output_size.md");

            long registeredSize = -1;
            var recentFiles = Substitute.For<IRecentFilesManager>();
            recentFiles
                .When(m => m.RegisterGeneratedFile(
                    Arg.Any<string>(), Arg.Any<RecentFileType>(), Arg.Any<IReadOnlyList<string>>(),
                    Arg.Any<long>(), Arg.Any<DateTime?>()))
                .Do(call => registeredSize = call.ArgAt<long>(3));

            new MDHandler(logger, null, recentFiles).ExportSelectedFolders(
                outputMarkdownPath,
                GetVectorStoreConfig(new List<string> { folder }));

            registeredSize.ShouldBe(new FileInfo(outputMarkdownPath).Length);
        }

        [SetUp]
        public void Setup()
        {
            testRootPath = Path.Combine(Path.GetTempPath(), "ConvertSelectedFoldersToDocxTests");
            Directory.CreateDirectory(testRootPath);
            outputDocxPath = Path.Combine(testRootPath, "output.docx");
        }
    }
}