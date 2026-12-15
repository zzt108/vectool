using NUnit.Framework;
using Shouldly;
using VecTool.Handlers.Traversal;

namespace UnitTests.Handlers
{
    [TestFixture]
    [NonParallelizable]
    public class MimeTypeProviderWorkingDirTests
    {
        [Test]
        public void IsFileValid_CurrentDirectoryElsewhere_StillFindsConfigFiles()
        {
            var original = Environment.CurrentDirectory;
            var tmp = Path.Combine(Path.GetTempPath(), "mime-wd-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var file = Path.Combine(tmp, "a.txt");
            File.WriteAllText(file, "hello");
            try
            {
                Environment.CurrentDirectory = tmp; // no Config\ folder here

                FileValidator.IsFileValid(file, outputPath: null).ShouldBeTrue();
            }
            finally
            {
                Environment.CurrentDirectory = original;
                Directory.Delete(tmp, true);
            }
        }
    }
}
