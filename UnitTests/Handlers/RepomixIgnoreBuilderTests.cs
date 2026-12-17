using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class RepomixIgnoreBuilderTests
    {
        // The include builder shares Accept with this builder; the --ignore wording must not drift.
        [Test]
        public void Build_CommaInPattern_IsSkippedWithTheIgnoreWording()
        {
            var ignore = RepomixIgnoreBuilder.Build([], ["a,b"]);

            ignore.Skipped.ShouldHaveSingleItem().ShouldBe("a,b: contains ',' which separates the --ignore list");
        }
    }
}
