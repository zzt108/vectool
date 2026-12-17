using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class RepomixArgumentsTests
    {
        private const string Target = @"C:\src\proj";
        private const string Output = @"C:\out\pack.xml";

        [Test]
        public void DefaultOptions_ProduceTodaysArguments()
        {
            var args = RepomixHandler.BuildRepomixArguments(Target, Output, @"C:\npm\repomix.cmd", new RepomixOptions());

            args.ShouldBe("--style xml --output \"C:/out/pack.xml\" \"C:/src/proj\"");
        }

        [Test]
        public void IncludeGlobs_AreQuotedAndCommaJoined()
        {
            var args = RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", new RepomixOptions(), null, ["**/*.cs", "**/README.md"]);

            args.ShouldBe("--style xml --include \"**/*.cs,**/README.md\" --output \"C:/out/pack.xml\" \"C:/src/proj\"");
        }

        [Test]
        public void IncludeAndIgnoreGlobs_AppearTogether()
        {
            var args = RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", new RepomixOptions(), ["**/obj/**"], ["**/*.cs"]);

            args.ShouldBe("--style xml --ignore \"**/obj/**\" --include \"**/*.cs\" --output \"C:/out/pack.xml\" \"C:/src/proj\"");
        }

        [Test]
        public void NoIncludeGlobs_NoIncludeArgument()
        {
            RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", new RepomixOptions(), null, []).ShouldNotContain("--include ");
        }

        [Test]
        public void Lean_AddsCompressionFlags()
        {
            var args = RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", RepomixOptions.Lean);

            args.ShouldContain("--compress");
            args.ShouldContain("--remove-comments");
            args.ShouldContain("--remove-empty-lines");
        }

        [Test]
        public void ConfigDiffsAndInstruction_AreQuotedWithForwardSlashes()
        {
            var options = new RepomixOptions(
                IncludeDiffs: true,
                InstructionFilePath: @"C:\tmp\instr.md",
                ConfigFilePath: @"C:\tmp\cfg.json");

            var args = RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", options);

            args.ShouldContain("--config \"C:/tmp/cfg.json\"");
            args.ShouldContain("--include-diffs");
            args.ShouldContain("--instruction-file-path \"C:/tmp/instr.md\"");
            args.ShouldNotContain("--compress");
        }

        [Test]
        public void Arguments_NeverDisableSecurityCheck()
        {
            var all = new RepomixOptions(true, true, true, null, true, "a", "b");

            RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", all)
                .ShouldNotContain("--no-security-check");
        }

        [Test]
        public void NoGlobs_AddNoIgnoreArgument()
        {
            RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", new RepomixOptions(), [])
                .ShouldNotContain("--ignore");
        }

        [Test]
        public void TwoGlobs_AreJoinedIntoOneIgnoreArgument()
        {
            RepomixHandler.BuildRepomixArguments(Target, Output, "repomix", new RepomixOptions(), ["**/obj/**", "**/*.log"])
                .ShouldContain("--ignore \"**/obj/**,**/*.log\"");
        }

        [Test]
        public void NpxCommand_StartsWithRepomixSubcommand()
        {
            RepomixHandler.BuildRepomixArguments(Target, Output, @"C:\Program Files\nodejs\npx.cmd", new RepomixOptions())
                .ShouldStartWith("repomix ");
        }
    }
}
