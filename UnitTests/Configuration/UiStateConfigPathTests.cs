using NUnit.Framework;
using Shouldly;
using VecTool.Core.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class UiStateConfigPathTests
    {
        [Test]
        public void InferConfigDirectory_AppDataPath_ReturnsExpandedParentFolder()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            UiStateConfig.InferConfigDirectory(@"%APPDATA%\VecTool\vectorStoreFolders.json").ShouldBe(appData + @"\VecTool");
        }

        [Test]
        public void InferConfigDirectory_NotConfigured_ReturnsNull()
        {
            UiStateConfig.InferConfigDirectory(null).ShouldBeNull();
        }
    }
}
