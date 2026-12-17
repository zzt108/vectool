using Reqnroll;
using Shouldly;
using NSubstitute;
using VecTool.Configuration;
using VecTool.Core.Abstractions;
using VecTool.Handlers;

namespace SpecCatalog
{
    [Binding]
    public sealed class RepomixSteps(PresetContext ctx)
    {
        private VectorStoreConfig? _passed;
        private List<string> _folders = [];
        private List<string> _files = [];
        private List<string> _vtIgnore = [];
        private RepomixIgnoreResult? _result;
        private RepomixIncludeResult? _include;
        private List<string> _includePatterns = [];
        private RepomixOptions? _passedOptions;

        [Given("the Repomix excluded {word} is {}")]
        public void GivenExcluded(string kind, TextArg pattern) =>
            (kind == "folder" ? _folders : _files).Add(pattern.Value!);

        [Given("the .vtignore contains:")]
        public void GivenVtIgnore(string text) => _vtIgnore = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        [When("the Repomix ignore globs are built")]
        public void WhenBuilt() => _result = RepomixIgnoreBuilder.Build(_folders, _files, _vtIgnore);

        [When("the handoff pack is built with the effective exclusions")]
        public async Task WhenHandoff()
        {
            var git = Substitute.For<IGitRunner>();
            git.BranchExistsAsync(default!, default!, default).ReturnsForAnyArgs(true);
            git.GetChangedFilesAsync(default!, default!, default).ReturnsForAnyArgs(["a.cs"]);
            await Builder(git).BuildAsync(ctx.Root, null, Path.Combine(ctx.Root, "out.xml"), Effective());
        }

        [When("the project overview is built with the effective exclusions")]
        public async Task WhenOverview() =>
            await Builder(Substitute.For<IGitRunner>()).BuildOverviewAsync(ctx.Root, Path.Combine(ctx.Root, "out.xml"), Effective());

        [Then("the Repomix run was given exclusions that become the ignore globs {}")]
        public void ThenPassed(TextArg globs)
        {
            _passed.ShouldNotBeNull();
            RepomixIgnoreBuilder.Build(_passed.ExcludedFolders, _passed.ExcludedFiles).Globs
                .ShouldBe((globs.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
        }

        private VectorStoreConfig Effective() =>
            new EffectiveExclusions(ctx.Store, () => ctx.Global).ApplyTo(ctx.Profiles.Values.Single());

        private HandoffPackBuilder Builder(IGitRunner git)
        {
            var runner = Substitute.For<IRepomixRunner>();
            runner.RunRepomixAsync(default!, default!, default, default, default).ReturnsForAnyArgs(ci =>
            {
                _passed = ci.ArgAt<VectorStoreConfig?>(2);
                _passedOptions = ci.ArgAt<RepomixOptions?>(3);
                return Task.FromResult<RepomixResult?>(null);
            });
            return new HandoffPackBuilder(runner, git, Substitute.For<IUserInterface>(), Path.Combine(ctx.Root, "none.md"));
        }

        private IReadOnlyList<string>? _fileGlobs;

        [When("Repomix reads a target folder whose .vtignore contains {} with excluded folder {}")]
        public void WhenFolderRead(TextArg lines, TextArg folder)
        {
            var dir = Path.Combine(Path.GetTempPath(), "vt-spec-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllLines(Path.Combine(dir, ".vtignore"), (lines.Value ?? "").Split('|'));
                var cfg = new VectorStoreConfig { ExcludedFolders = [folder.Value!], ExcludedFiles = [] };
                _fileGlobs = RepomixHandler.BuildIgnore(dir, cfg);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Then("the Repomix file-based globs are {}")]
        public void ThenFileGlobs(TextArg expected) => string.Join(",", _fileGlobs!).ShouldBe(expected.Value ?? "");

        [Then("the Repomix globs are {}")]
        public void ThenGlobs(TextArg expected) => string.Join(",", _result!.Globs).ShouldBe(expected.Value ?? "");

        // Patterns are separated by '|' because a pattern may itself contain a comma.
        [Given("the profile include patterns are {}")]
        public void GivenIncludePatterns(TextArg patterns) =>
            _includePatterns = (patterns.Value ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();

        [When("the Repomix include globs are built")]
        public void WhenIncludeBuilt() =>
            _include = RepomixHandler.BuildIncludeGlobs(new VectorStoreConfig { IncludedFiles = _includePatterns }, new RepomixOptions());

        [Then("the Repomix include globs are {}")]
        public void ThenIncludeGlobs(TextArg expected) =>
            string.Join(",", _include!.Globs).ShouldBe(expected.Value ?? "");

        [Then("the Repomix arguments contain {}")]
        public void ThenArgsContain(TextArg text) =>
            RepomixHandler.BuildRepomixArguments(@"C:\t", @"C:\o.xml", "repomix", new RepomixOptions(), null, _include!.Globs)
                .ShouldContain(text.Value!);

        [Then("the Repomix arguments have no --include")]
        public void ThenArgsNoInclude() =>
            RepomixHandler.BuildRepomixArguments(@"C:\t", @"C:\o.xml", "repomix", new RepomixOptions(), null, _include!.Globs)
                .ShouldNotContain("--include");

        [Then("the Repomix include warning lists {int} skipped patterns")]
        public void ThenIncludeWarning(int count) => _include!.Skipped.Count.ShouldBe(count);

        // "[NL]" in a cell stands for a line break (Gherkin turns "\n" into a real one, which no step phrase matches), so a multi-line warning fits in one table cell.
        [Then("the Repomix include warning says {}")]
        public void ThenIncludeWarningSays(TextArg expected) =>
            RepomixHandler.IncludeWarning(_include!)
                .ShouldBe(expected.Value?.Replace("[NL]", "\n"));

        [Then("the include globs for the handoff options are {}")]
        public void ThenHandoffIncludeGlobs(TextArg expected) =>
            string.Join(",", RepomixHandler.BuildIncludeGlobs(_passed, _passedOptions!).Globs).ShouldBe(expected.Value ?? "");

        [Then("the include globs for the overview options are {}")]
        public void ThenOverviewIncludeGlobs(TextArg expected) =>
            string.Join(",", RepomixHandler.BuildIncludeGlobs(_passed, _passedOptions ?? new RepomixOptions()).Globs).ShouldBe(expected.Value ?? "");

        [Then("the Repomix skipped entries are {}")]
        public void ThenSkipped(TextArg text)
        {
            if (string.IsNullOrEmpty(text.Value))
            {
                _result!.Skipped.ShouldBeEmpty();
            }
            else
            {
                _result!.Skipped.Count.ShouldBe(1);
                _result.Skipped[0].ShouldContain(text.Value);
            }
        }
    }
}
