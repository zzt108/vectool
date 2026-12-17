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

        // Repomix 1.8.0 stops honouring .gitignore when .gitignore itself is in --ignore.
        [Test]
        public void Build_GitignoreFileInExcludedFiles_ProducesNoGlob()
        {
            var ignore = RepomixIgnoreBuilder.Build([], [".gitignore", "*.log"]);

            ignore.Globs.ShouldBe(["**/*.log"]);
            ignore.Skipped.ShouldBeEmpty();
        }

        [TestCase(".gitignore")]
        [TestCase("/.gitignore")]
        public void Build_GitignoreFileInVtIgnore_ProducesNoGlob(string line)
        {
            var ignore = RepomixIgnoreBuilder.Build([], [], [line, "obj/"]);

            ignore.Globs.ShouldBe(["**/obj/**"]);
            ignore.Skipped.ShouldBeEmpty();
        }
    }
}
