using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;
using Shouldly;
using VecTool.Configuration;
using VecTool.Core.Helpers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace SpecCatalog
{
    [Binding]
    public sealed class RunTestsSteps(PresetContext ctx)
    {
        private string? _folder;
        private string? _selected;
        private string[] _hits = [];
        private string[] _discovery = [];
        private HashSet<string> _existing = new(StringComparer.OrdinalIgnoreCase);
        private Func<string?> _pick = () => null;
        private string? _pickStart;
        private bool _pickerShown;
        private string? _ranOn;
        private FolderProfileViewModel? _folders;

        [Given("a project folder holding the files {}")]
        public void GivenFolder(TextArg files) => GivenFolderWithSelected(files, new TextArg(""));

        // An entry ending in "/" is an empty folder (e.g. "repo/.git/"); "selected" is the folder, relative to
        // the fixture root, that the user selects ("" = the root itself).
        [Given("a project folder with the files {} and the selected folder {}")]
        public void GivenFolderWithSelected(TextArg files, TextArg selected)
        {
            _folder = Path.Combine(Path.GetTempPath(), "vt-spec-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            foreach (var relative in Split(files.Value))
            {
                var path = Path.Combine(_folder, relative);
                if (relative.EndsWith('/'))
                {
                    Directory.CreateDirectory(path);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "");
            }

            _selected = Path.GetFullPath(Path.Combine(_folder, selected.Value ?? ""));
        }

        [When("the solution files are discovered")]
        public void WhenDiscovered() =>
            _hits = Configuration.FindSolutionFiles(new VectorStoreConfig(_selected ?? _folder!));

        // The upward walk also sees ancestors of the temp folder, so only hits inside the fixture count.
        [Then("the discovered solutions inside the folder are {}")]
        public void ThenFound(TextArg expected)
        {
            var inside = _hits
                .Where(h => h.StartsWith(_folder!, StringComparison.OrdinalIgnoreCase))
                .Select(h => Path.GetRelativePath(_folder!, h))
                .OrderBy(n => n);
            inside.ShouldBe(Split(expected.Value).Select(n => n.Replace('/', Path.DirectorySeparatorChar)).OrderBy(n => n));
        }

        // ---- Run Tests flow (real ActionsViewModel over fake seams)

        [Given("the discovery finds {}")]
        public void GivenDiscovery(TextArg files) => _discovery = Split(files.Value).ToArray();

        [Given("the existing files are {}")]
        public void GivenExisting(TextArg files) => _existing = new(Split(files.Value), StringComparer.OrdinalIgnoreCase);

        [Given("the profile {} remembers the solution {}")]
        public void GivenRemembers(TextArg profile, TextArg path) => ctx.Profiles[profile.Value!].TestSolution = path.Value;

        [Given("the picker answers {}")]
        public void GivenPickerAnswers(TextArg path) => _pick = () => path.Value;

        [Given("the picker is cancelled")]
        public void GivenPickerCancelled() => _pick = () => null;

        [Given("the picker first switches to the profile {} and then answers {}")]
        public void GivenPickerSwitches(TextArg profile, TextArg path) => _pick = () =>
        {
            _folders!.SelectedProfile = profile.Value;
            return path.Value;
        };

        [When("Run Tests runs for the profile {}")]
        public async Task WhenRunTests(TextArg profile)
        {
            _folders = ConsumerSteps.Folders(ctx, profile.Value!);
            var dialogs = Substitute.For<IDialogService>();
            dialogs.PickSaveFileAsync(default!, default!, default!).ReturnsForAnyArgs(@"C:\out\x.md");
            dialogs.PickOpenFileAsync(default!, default, default!).ReturnsForAnyArgs(ci =>
            {
                _pickerShown = true;
                _pickStart = ci.ArgAt<string?>(1);
                return _pick();
            });

            var factory = Substitute.For<IHandlerFactory>();
            factory.CreateTestRunner(default!, default!, default!, default!, default!).ReturnsForAnyArgs(ci =>
            {
                _ranOn = ci.ArgAt<string>(0);
                return Substitute.For<VecTool.Studio.ViewModels.Seams.ITestRunner>();
            });

            var paths = Substitute.For<IOutputPathSuggester>();
            paths.SuggestAsync(default!, default!, default, default!).ReturnsForAnyArgs(@"C:\out\p.md");
            paths.GetBranchNameAsync(default!).ReturnsForAnyArgs("main");

            var solutions = Substitute.For<ISolutionFinder>();
            solutions.Find(default!).ReturnsForAnyArgs(_ => _discovery);
            solutions.Exists(default!).ReturnsForAnyArgs(ci => _existing.Contains(ci.ArgAt<string>(0)));

            var state = new ShellState();
            var runner = new ActionRunner(_folders, state, dialogs, NullLogger<ActionRunner>.Instance);
            var vm = new ActionsViewModel(runner, _folders, state, dialogs, factory, paths, solutions);
            await vm.RunTestsCommand.ExecuteAsync(null);
        }

        [Then("the picker was shown")]
        public void ThenPickerShown() => _pickerShown.ShouldBeTrue();

        [Then("the picker was not shown")]
        public void ThenPickerNotShown() => _pickerShown.ShouldBeFalse();

        [Then("the picker started at {}")]
        public void ThenPickerStart(TextArg path) => _pickStart.ShouldBe(path.Value);

        [Then("the tests ran on {}")]
        public void ThenRanOn(TextArg path) => _ranOn.ShouldBe(path.Value);

        [Then("no tests ran")]
        public void ThenNoTests() => _ranOn.ShouldBeNull();

        [Then("the profile {} remembers {}")]
        public void ThenRemembers(TextArg profile, TextArg path) => ctx.Profiles[profile.Value!].TestSolution.ShouldBe(path.Value);

        [Then("the profile {} has no remembered solution")]
        public void ThenRemembersNothing(TextArg profile) => ctx.Profiles[profile.Value!].TestSolution.ShouldBeNull();

        [AfterScenario]
        public void CleanUp()
        {
            if (_folder is not null && Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        private static List<string> Split(string? text) =>
            string.IsNullOrEmpty(text) ? [] : text.Split(',').Select(e => e.Trim()).ToList();
    }
}
