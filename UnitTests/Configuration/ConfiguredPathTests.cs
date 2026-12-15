using NUnit.Framework;
using Shouldly;
using VecTool.Configuration.Helpers;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class ConfiguredPathTests
    {
        [Test]
        public void ResolvePath_AppDataVariable_IsExpanded()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            ConfiguredPath.Resolve(@"%APPDATA%\VecTool\x.json").ShouldBe(appData + @"\VecTool\x.json");
        }

        [Test]
        public void ResolvePath_PlainPath_IsUnchanged()
        {
            ConfiguredPath.Resolve(@"C:\a\b.json").ShouldBe(@"C:\a\b.json");
        }

        [TestCase(null)]
        [TestCase("  ")]
        public void ResolvePath_NullOrWhitespace_ReturnsNull(string? raw)
        {
            ConfiguredPath.Resolve(raw).ShouldBeNull();
        }

        [Test]
        public void ResolvePath_UnknownVariable_IsUnchanged()
        {
            ConfiguredPath.Resolve(@"%NOPE_VT_X%\x").ShouldBe(@"%NOPE_VT_X%\x");
        }
    }
}
