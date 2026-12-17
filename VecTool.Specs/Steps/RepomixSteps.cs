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
