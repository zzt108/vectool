using NUnit.Framework;
using Shouldly;
using VecTool.Utils;

namespace UnitTests.Handlers
{
    [TestFixture]
    [NonParallelizable]
    public class MimeTypeProviderWorkingDirTests
    {
        // Calls the loader directly: the static cache of MimeTypeProvider would hide a regression
        // if any earlier test had already triggered the static constructor.
        [Test]
        public void LoadDictionaryFromFile_CurrentDirectoryElsewhere_FindsConfigInAppFolder()
        {
            var original = Environment.CurrentDirectory;
            var tmp = Path.Combine(Path.GetTempPath(), "mime-wd-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                Environment.CurrentDirectory = tmp; // no Config\ folder here

                var dict = MimeTypeProvider.LoadDictionaryFromFile("Config\\mimeTypes.json");

                dict.ShouldNotBeEmpty();
            }
            finally
            {
                Environment.CurrentDirectory = original;
                Directory.Delete(tmp, true);
            }
        }
    }
}
