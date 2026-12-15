using NSubstitute;
using NUnit.Framework;
using System.Text.Json;
using VecTool.Configuration;
using Shouldly;
using UnitTests.Fakes;
using VecTool.Core.Abstractions;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class HandoffPackBuilderTests
    {
        private string root = null!;
        private IRepomixRunner repomix = null!;
        private FakeGitRunner git = null!;
        private IUserInterface ui = null!;
        private HandoffPackBuilder builder = null!;
        private string userMd = null!;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "vt-handoff-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            repomix = Substitute.For<IRepomixRunner>();
            git = new FakeGitRunner { RepoRoot = root };
            ui = Substitute.For<IUserInterface>();
            userMd = Path.Combine(root, "user", "CLAUDE.md");
            builder = new HandoffPackBuilder(repomix, git, ui, userMd);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(root, recursive: true);

        private void MakeDoc(params string[] names)
        {
            foreach (var n in names) Directory.CreateDirectory(Path.Combine(root, ".doc", n));
        }

        // --- FindActiveFeatureFolder ---

        [Test]
        public void FindActiveFeatureFolder_PicksNewestByDatePrefix()
        {
            MakeDoc("26-12-01 a", "26-12-15 b");

            builder.FindActiveFeatureFolder(root).ShouldBe(Path.Combine(root, ".doc", "26-12-15 b"));
        }

        [Test]
        public void FindActiveFeatureFolder_IgnoresFoldersWithoutDatePrefix()
        {
            MakeDoc("plans", "26-12-01 a");

            builder.FindActiveFeatureFolder(root).ShouldBe(Path.Combine(root, ".doc", "26-12-01 a"));
        }

        [Test]
        public void FindActiveFeatureFolder_NoDocFolder_ReturnsNull()
            => builder.FindActiveFeatureFolder(root).ShouldBeNull();

        // --- ResolveRepoRootAsync ---

        [Test]
        public async Task ResolveRepoRoot_InsideRepo_ReturnsRoot()
        {
            (await builder.ResolveRepoRootAsync(@"C:\any")).ShouldBe(root);
        }

        [Test]
        public async Task ResolveRepoRoot_NotARepo_ShowsErrorAndReturnsNull()
        {
            git.RepoRoot = null;

            (await builder.ResolveRepoRootAsync(@"C:\any")).ShouldBeNull();
            ui.Received(1).ShowMessage(Arg.Any<string>(), Arg.Any<string>(), MessageType.Error);
        }

        // --- BuildAsync (handoff pack) ---

        private sealed record Captured(RepomixOptions Options, string Target, string Instruction, string ConfigJson);

        private Captured? captured;

        /// <summary>Makes the substitute read the temp files while they still exist, then return a result.</summary>
        private void CaptureRun(bool fail = false)
        {
            repomix.RunRepomixAsync(default!, default!, default, default, default)
                .ReturnsForAnyArgs(ci =>
                {
                    var o = ci.ArgAt<RepomixOptions>(3);
                    captured = new Captured(
                        o,
                        ci.ArgAt<string>(0),
                        o.InstructionFilePath is { } i ? File.ReadAllText(i) : "",
                        o.ConfigFilePath is { } c ? File.ReadAllText(c) : "");
                    return Task.FromResult<RepomixResult?>(fail ? null : new RepomixResult("out.xml", 42));
                });
        }

        private string MakeFeature(string name = "26-12-15 feat")
        {
            var dir = Path.Combine(root, ".doc", name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private void WriteFile(string path, params string[] lines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, lines);
        }

        [Test]
        public async Task BuildAsync_IncludesFeatureGlobAndChangedFiles_InOptionsAndConfig()
        {
            var feature = MakeFeature();
            git.ChangedFiles = new[] { "src/a.cs", "src/b.cs" };
            CaptureRun();

            var result = await builder.BuildAsync(root, feature, "out.xml");

            result!.TotalTokens.ShouldBe(42);
            var c = captured!;
            c.Target.ShouldBe(root);
            c.Options.Include.ShouldBe(new[] { ".doc/26-12-15 feat/**", "src/a.cs", "src/b.cs" });
            c.Options.IncludeDiffs.ShouldBeTrue();
            c.Options.RemoveEmptyLines.ShouldBeTrue();
            c.Options.Compress.ShouldBeFalse();
            c.Options.RemoveComments.ShouldBeFalse();
            JsonDocument.Parse(c.ConfigJson).RootElement.GetProperty("include")
                .EnumerateArray().Select(e => e.GetString()).ShouldBe(c.Options.Include);
        }

        [Test]
        public async Task BuildAsync_InstructionFile_HoldsHandoffTextUserThenProject_WithoutImportLines()
        {
            var feature = MakeFeature();
            WriteFile(userMd, "USER-RULE", "@~/.claude/tone/x.md");
            WriteFile(Path.Combine(root, "CLAUDE.md"), "PROJECT-RULE", "  @other/import.md");
            CaptureRun();

            await builder.BuildAsync(root, feature, "out.xml");

            var text = captured!.Instruction;
            var handoff = text.IndexOf("Handoff: continue this feature", StringComparison.Ordinal);
            var user = text.IndexOf("USER-RULE", StringComparison.Ordinal);
            var project = text.IndexOf("PROJECT-RULE", StringComparison.Ordinal);
            handoff.ShouldBeGreaterThanOrEqualTo(0);
            user.ShouldBeGreaterThan(handoff);
            project.ShouldBeGreaterThan(user);
            text.ShouldNotContain("@~/.claude");
            text.ShouldNotContain("@other");
        }

        [Test]
        public async Task BuildAsync_MissingClaudeMdFiles_AreSkipped()
        {
            var feature = MakeFeature();
            WriteFile(Path.Combine(root, "CLAUDE.md"), "PROJECT-RULE");
            CaptureRun();

            await builder.BuildAsync(root, feature, "out.xml");

            captured!.Instruction.ShouldContain("PROJECT-RULE");
            captured.Instruction.ShouldNotContain("User instructions");
        }

        [Test]
        public async Task BuildAsync_TempFilesAreDeleted_AfterSuccess()
        {
            CaptureRun();

            await builder.BuildAsync(root, MakeFeature(), "out.xml");

            File.Exists(captured!.Options.InstructionFilePath!).ShouldBeFalse();
            File.Exists(captured.Options.ConfigFilePath!).ShouldBeFalse();
        }

        [Test]
        public async Task BuildAsync_TempFilesAreDeleted_WhenRepomixFails()
        {
            CaptureRun(fail: true);

            var result = await builder.BuildAsync(root, MakeFeature(), "out.xml");

            result.ShouldBeNull();
            File.Exists(captured!.Options.InstructionFilePath!).ShouldBeFalse();
            File.Exists(captured.Options.ConfigFilePath!).ShouldBeFalse();
        }

        [Test]
        public void BuildAsync_TempFilesAreDeleted_WhenRepomixThrows()
        {
            string? instr = null, cfg = null;
            repomix.RunRepomixAsync(default!, default!, default, default, default)
                .ReturnsForAnyArgs<Task<RepomixResult?>>(ci =>
                {
                    var o = ci.ArgAt<RepomixOptions>(3);
                    instr = o.InstructionFilePath; cfg = o.ConfigFilePath;
                    throw new InvalidOperationException("boom");
                });

            Should.Throw<InvalidOperationException>(() => builder.BuildAsync(root, MakeFeature(), "out.xml"));

            File.Exists(instr!).ShouldBeFalse();
            File.Exists(cfg!).ShouldBeFalse();
        }

        [Test]
        public async Task BuildAsync_NoFeatureFolder_ContinuesWithWarning()
        {
            git.ChangedFiles = new[] { "src/a.cs" };
            CaptureRun();

            var result = await builder.BuildAsync(root, null, "out.xml");

            result.ShouldNotBeNull();
            captured!.Options.Include.ShouldBe(new[] { "src/a.cs" });
            ui.Received(1).ShowMessage(Arg.Is<string>(m => m.Contains("No feature folder")), Arg.Any<string>(), MessageType.Warning);
        }

        [Test]
        public async Task BuildAsync_FeatureFolderOutsideRepo_IsNotIncluded_AndWarns()
        {
            var outside = Path.Combine(Path.GetTempPath(), "vt-outside-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            try
            {
                git.ChangedFiles = new[] { "src/a.cs" };
                CaptureRun();

                await builder.BuildAsync(root, outside, "out.xml");

                captured!.Options.Include.ShouldBe(new[] { "src/a.cs" });
                ui.Received(1).ShowMessage(Arg.Is<string>(m => m.Contains("No feature folder")), Arg.Any<string>(), MessageType.Warning);
            }
            finally { Directory.Delete(outside); }
        }

        [Test]
        public async Task BuildAsync_UsesMainWhenMasterIsMissing()
        {
            git.ExistingBranches.Clear();
            git.ExistingBranches.Add("main");
            var seenBase = (string?)null;
            var spy = Substitute.For<IGitRunner>();
            spy.BranchExistsAsync(root, "master", Arg.Any<CancellationToken>()).Returns(false);
            spy.BranchExistsAsync(root, "main", Arg.Any<CancellationToken>()).Returns(true);
            spy.GetChangedFilesAsync(root, Arg.Do<string>(b => seenBase = b), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<IReadOnlyList<string>>(new List<string>()));
            CaptureRun();

            await new HandoffPackBuilder(repomix, spy, ui, userMd).BuildAsync(root, MakeFeature(), "out.xml");

            seenBase.ShouldBe("main");
        }

        [Test]
        public async Task BuildAsync_BraceInName_WarnsInsteadOfDroppingSilently()
        {
            git.ChangedFiles = new[] { "src/{a,b}.cs" };
            CaptureRun();

            await builder.BuildAsync(root, MakeFeature(), "out.xml");

            ui.Received().ShowMessage(Arg.Is<string>(m => m.Contains("src/{a,b}.cs")), Arg.Any<string>(), MessageType.Warning);
        }

        [Test]
        public async Task BuildAsync_NotAGitRepo_ShowsErrorAndDoesNotCallRepomix()
        {
            var spy = Substitute.For<IGitRunner>();
            spy.GetChangedFilesAsync(default!, default!, default).ReturnsForAnyArgs<Task<IReadOnlyList<string>>>(
                _ => throw new InvalidOperationException("not a repo"));

            var result = await new HandoffPackBuilder(repomix, spy, ui, userMd).BuildAsync(root, MakeFeature(), "out.xml");

            result.ShouldBeNull();
            ui.Received().ShowMessage(Arg.Any<string>(), Arg.Any<string>(), MessageType.Error);
            await repomix.DidNotReceiveWithAnyArgs().RunRepomixAsync(default!, default!, default, default, default);
        }

        [Test]
        public async Task BuildAsync_NoFeatureAndNoChangedFiles_WarnsAndDoesNotCallRepomix()
        {
            git.ChangedFiles = Array.Empty<string>();

            var result = await builder.BuildAsync(root, null, "out.xml");

            result.ShouldBeNull();
            ui.Received().ShowMessage(Arg.Is<string>(m => m.Contains("Nothing to hand off")), Arg.Any<string>(), MessageType.Warning);
            await repomix.DidNotReceiveWithAnyArgs().RunRepomixAsync(default!, default!, default, default, default);
        }

        [Test]
        public async Task BuildAsync_OutputInsideRepo_Warns()
        {
            git.ChangedFiles = new[] { "src/a.cs" };
            CaptureRun();

            await builder.BuildAsync(root, MakeFeature(), Path.Combine(root, "pack.xml"));

            ui.Received().ShowMessage(Arg.Is<string>(m => m.Contains("output file is inside the repository")), Arg.Any<string>(), MessageType.Warning);
        }

        [Test]
        public async Task BuildAsync_OutputOutsideRepo_DoesNotWarnAboutOutput()
        {
            git.ChangedFiles = new[] { "src/a.cs" };
            CaptureRun();

            await builder.BuildAsync(root, MakeFeature(), Path.Combine(Path.GetTempPath(), "pack.xml"));

            ui.DidNotReceive().ShowMessage(Arg.Is<string>(m => m.Contains("output file is inside")), Arg.Any<string>(), Arg.Any<MessageType>());
        }

        // --- BuildOverviewAsync ---

        [Test]
        public async Task BuildOverviewAsync_OutputInsideRepo_WarnsButStillRuns()
        {
            CaptureRun();

            (await builder.BuildOverviewAsync(root, Path.Combine(root, "overview.xml"))).ShouldNotBeNull();

            ui.Received().ShowMessage(Arg.Is<string>(m => m.Contains("output file is inside the repository")), Arg.Any<string>(), MessageType.Warning);
        }

        [Test]
        public async Task BuildOverviewAsync_IsLean_WholeRepo_NoIncludeList_NoConfig()
        {
            CaptureRun();

            var result = await builder.BuildOverviewAsync(root, "out.xml");

            result!.TotalTokens.ShouldBe(42);
            var c = captured!;
            c.Target.ShouldBe(root);
            c.Options.Compress.ShouldBeTrue();
            c.Options.RemoveComments.ShouldBeTrue();
            c.Options.RemoveEmptyLines.ShouldBeTrue();
            c.Options.Include.ShouldBeNull();
            c.Options.ConfigFilePath.ShouldBeNull();
            c.Options.IncludeDiffs.ShouldBeFalse();
        }

        [Test]
        public async Task BuildOverviewAsync_Instruction_IsOverviewTextPlusProjectClaudeMd_NotUserClaudeMd()
        {
            WriteFile(userMd, "USER-RULE");
            WriteFile(Path.Combine(root, "CLAUDE.md"), "PROJECT-RULE", "@import.md");
            CaptureRun();

            await builder.BuildOverviewAsync(root, "out.xml");

            var text = captured!.Instruction;
            text.ShouldContain("Project overview");
            text.ShouldContain("PROJECT-RULE");
            text.ShouldNotContain("USER-RULE");
            text.ShouldNotContain("@import.md");
            text.ShouldNotContain("Handoff: continue this feature");
        }

        [Test]
        public async Task BuildOverviewAsync_TempFileDeleted_AlsoWhenRepomixFails()
        {
            CaptureRun(fail: true);

            (await builder.BuildOverviewAsync(root, "out.xml")).ShouldBeNull();

            File.Exists(captured!.Options.InstructionFilePath!).ShouldBeFalse();
        }
    }
}
