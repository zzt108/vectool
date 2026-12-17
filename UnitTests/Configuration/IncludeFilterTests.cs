using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class IncludeFilterTests
    {
        [Test]
        public void IsFileIncluded_NullEntry_DoesNotThrowAndCountsAsEmpty()
        {
            var config = new VectorStoreConfig { IncludedFiles = new List<string> { null! } };

            config.IsFileIncluded("a.cs").ShouldBeTrue();
        }

        [Test]
        public void IsFileExcluded_NullEntryNextToPattern_DoesNotThrowAndPatternStillApplies()
        {
            var config = new VectorStoreConfig { ExcludedFiles = new List<string> { null!, "*.md" } };

            config.IsFileExcluded("a.md").ShouldBeTrue();
            config.IsFileExcluded("a.cs").ShouldBeFalse();
        }

        [Test]
        public void IsFileIncluded_NullEntryNextToPattern_PatternStillApplies()
        {
            var config = new VectorStoreConfig { IncludedFiles = new List<string> { null!, "*.cs" } };

            config.IsFileIncluded("a.cs").ShouldBeTrue();
            config.IsFileIncluded("a.md").ShouldBeFalse();
        }
    }
}
