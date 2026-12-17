using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class RepomixIncludeBuilderTests
    {
        [Test]
        public void Build_FileNamePatterns_MapToRecursiveGlobs()
        {
            var result = RepomixIncludeBuilder.Build(["*.cs", "README.md"]);

            result.Globs.ShouldBe(["**/*.cs", "**/README.md"]);
            result.Skipped.ShouldBeEmpty();
        }

        [Test]
        public void Build_BlankAndNullEntries_AreIgnoredSilently()
        {
            var result = RepomixIncludeBuilder.Build([null, "", "  ", "*.cs"]);

            result.Globs.ShouldBe(["**/*.cs"]);
            result.Skipped.ShouldBeEmpty();
        }

        [Test]
        public void Build_DuplicatePatterns_AreKeptOnce()
        {
            RepomixIncludeBuilder.Build(["*.cs", " *.cs "]).Globs.ShouldBe(["**/*.cs"]);
        }

        [Test]
        public void Build_CaseIsKept()
        {
            RepomixIncludeBuilder.Build(["readme.md"]).Globs.ShouldBe(["**/readme.md"]);
        }

        [TestCase("*.", "ending in '.'")]
        [TestCase("a,b", "','")]
        [TestCase("a\"b", "'\"'")]
        [TestCase("src/*.cs", "path separators")]
        [TestCase("src\\*.cs", "path separators")]
        [TestCase("[cC]s", "'['")]
        [TestCase("!*.cs", "negation")]
        public void Build_UnsupportedPattern_IsSkippedWithReason(string pattern, string reason)
        {
            var result = RepomixIncludeBuilder.Build([pattern]);

            result.Globs.ShouldBeEmpty();
            result.Skipped.ShouldHaveSingleItem().ShouldContain(reason);
        }

        [Test]
        public void Build_MixedList_KeepsTheGoodOnesAndReportsTheBad()
        {
            var result = RepomixIncludeBuilder.Build(["*.cs", "*."]);

            result.Globs.ShouldBe(["**/*.cs"]);
            result.Skipped.Count.ShouldBe(1);
        }
    }
}
