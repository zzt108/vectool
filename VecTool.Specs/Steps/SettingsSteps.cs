using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;
using VecTool.Studio.ViewModels.Settings;

namespace SpecCatalog
{
    /// <summary>The Settings tab ViewModel over fake seams (store, dialogs, shell, .vtignore files).</summary>
    [Binding]
    public sealed class SettingsSteps(PresetContext ctx)
    {
        private Dictionary<string, VectorStoreConfig> _profiles => ctx.Profiles;
        private readonly IProfileStore _store = Substitute.For<IProfileStore>();
        private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
        private readonly IVtIgnoreFiles _vtIgnore = Substitute.For<IVtIgnoreFiles>();
        private readonly IFileShellService _shell = Substitute.For<IFileShellService>();
        private readonly HashSet<string> _existing = new(StringComparer.OrdinalIgnoreCase);
        private FolderProfileViewModel _folders = null!;
        private ExclusionSettingsViewModel _vm = null!;

        private static List<string> Split(string text) =>
            text.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

        [Given("the user answers {} to the question")]
        public void GivenAnswer(TextArg answer) =>
            _dialogs.ConfirmAsync(default!, default!).ReturnsForAnyArgs(answer.Value == "Yes");

        [Given("saving the profiles fails")]
        public void GivenSaveFails() =>
            _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk full"));

        [Given("the folder {} has a .vtignore")]
        public void GivenVtIgnoreExists(TextArg folder) => _existing.Add(folder.Value!);

        [Given("the Settings tab is opened on the profile {}")]
        [When("the Settings tab is opened on the profile {}")]
        public async Task OpenTab(TextArg name)
        {
            _store.LoadAll().Returns(_profiles);
            _store.CreateDefault().Returns(_ => new VectorStoreConfig());
            _vtIgnore.Exists(Arg.Any<string>()).Returns(ci => _existing.Contains(ci.Arg<string>()));
            _vtIgnore.PathFor(Arg.Any<string>()).Returns(ci => Path.Combine(ci.Arg<string>(), ".vtignore"));
            var effective = new EffectiveExclusions(ctx.Store, () => ctx.Global);
            _folders = new FolderProfileViewModel(
                _store, effective, Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
            _vm = new ExclusionSettingsViewModel(
                _folders, effective, ctx.Store, _dialogs, _vtIgnore, _shell,
                NullLogger<ExclusionSettingsViewModel>.Instance, (_, _) => Task.CompletedTask);
            _folders.SelectedProfile = name.Value;
            await _vm.WhenIdleAsync();
        }

        [When("the user ticks the preset {}")]
        public void WhenTick(TextArg preset) => _vm.Presets.Single(p => p.Name == preset.Value).IsChecked = true;

        [When("the user types the extra folders {}")]
        public async Task WhenFolders(TextArg folders)
        {
            _vm.FoldersText = string.Join(Environment.NewLine, Split(folders.Value ?? ""));
            await _vm.WhenIdleAsync();
        }

        [When("the user saves")]
        public Task WhenSave() => _vm.SaveCommand.ExecuteAsync(null);

        [When("the user reverts")]
        public Task WhenRevert() => _vm.RevertCommand.ExecuteAsync(null);

        [When("the user selects the profile {}")]
        public async Task WhenSelect(TextArg name)
        {
            _folders.SelectedProfile = name.Value;
            await _vm.WhenIdleAsync();
        }

        [When("the user opens the .vtignore of the folder {}")]
        public Task WhenOpenVtIgnore(TextArg folder) => _vm.OpenVtIgnoreCommand.ExecuteAsync(folder.Value);

        [Then("the checked presets are {}")]
        public void ThenChecked(TextArg presets) =>
            string.Join(",", _vm.Presets.Where(p => p.IsChecked).Select(p => p.Name)).ShouldBe(presets.Value ?? "");

        [Then("the extra folders are {}")]
        public void ThenFolders(TextArg folders) =>
            string.Join(",", _vm.FoldersText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                .ShouldBe(folders.Value ?? "");

        [When("the user types the include text:")]
        public async Task WhenInclude(string text)
        {
            _vm.IncludedFilesText = text;
            await _vm.WhenIdleAsync();
        }

        [Then("the include text is {}")]
        public void ThenIncludeText(TextArg expected) =>
            string.Join(",", _vm.IncludedFilesText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                .ShouldBe(expected.Value ?? "");

        [Then("the stored profile {} has included files {}")]
        public void ThenStoredIncluded(TextArg name, TextArg files) =>
            string.Join(",", _profiles[name.Value!].IncludedFiles).ShouldBe(files.Value ?? "");

        [When("the user clears the test solution")]
        public Task WhenClearSolution() => _vm.ClearTestSolutionCommand.ExecuteAsync(null);

        // What Run Tests does after a pick: the store method that also raises ProfilesChanged.
        [When("Run Tests stores the solution {} for the profile {}")]
        public Task WhenRunTestsStores(TextArg path, TextArg name) => _folders.UpdateTestSolutionAsync(name.Value!, path.Value);

        [Then("the test solution row shows {}")]
        public void ThenSolutionRow(TextArg text) => _vm.TestSolutionDisplay.ShouldBe(text.Value);

        [Then("Clear test solution is {word}")]
        public void ThenClearState(string state) =>
            _vm.ClearTestSolutionCommand.CanExecute(null).ShouldBe(state switch
            {
                "enabled" => true,
                "disabled" => false,
                _ => throw new ArgumentException($"Unknown state <{state}>; use enabled or disabled."),
            });

        [Then("the stored profile {} has no test solution")]
        public void ThenNoSolution(TextArg name) => _profiles[name.Value!].TestSolution.ShouldBeNull();

        [Then("the profile store was saved {int} time(s)")]
        public void ThenSaved(int times) =>
            _store.Received(times).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());

        [Then("the stored profile {} has presets {}, files {} and folders {}")]
        public void ThenStored(TextArg name, TextArg presets, TextArg files, TextArg folders)
        {
            var profile = _profiles[name.Value!];
            string.Join(",", profile.Presets).ShouldBe(presets.Value ?? "");
            string.Join(",", profile.ExcludedFiles).ShouldBe(files.Value ?? "");
            string.Join(",", profile.ExcludedFolders).ShouldBe(folders.Value ?? "");
        }

        [Then("an error message is shown mentioning {}")]
        public async Task ThenError(TextArg cause) =>
            await _dialogs.Received().ShowMessageAsync(
                Arg.Any<string>(), Arg.Is<string>(m => m.Contains(cause.Value!)), VecTool.Handlers.MessageType.Error);

        [Then("the Settings tab has unsaved changes")]
        public void ThenDirty() => _vm.IsDirty.ShouldBeTrue();

        [Then("the Settings tab has no unsaved changes")]
        public void ThenClean() => _vm.IsDirty.ShouldBeFalse();

        [Then("the Settings tab shows the profile {}")]
        public void ThenProfile(TextArg name) => _vm.ProfileName.ShouldBe(name.Value);

        [Then("the user was asked {}")]
        public async Task ThenAsked(TextArg message) =>
            await _dialogs.Received().ConfirmAsync(Arg.Any<string>(), message.Value!);

        [Then("the user was not asked anything")]
        public async Task ThenNotAsked() =>
            await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!);

        [Then("the preview lists the folder {} from {}")]
        public void ThenPreview(TextArg pattern, TextArg source) =>
            _vm.Preview.ShouldContain(r => r.Kind == "folder" && r.Pattern == pattern.Value && r.Source == source.Value);

        [When("the user filters the preview by {}")]
        public void WhenFilter(TextArg text) => _vm.PreviewFilter = text.Value ?? "";

        [Then("the preview shows {}")]
        public void ThenPreviewShows(TextArg patterns) =>
            string.Join(",", _vm.Preview.Select(r => r.Pattern)).ShouldBe(patterns.Value ?? "");

        [Then("the preview summary is {}")]
        public void ThenSummary(TextArg summary) => _vm.PreviewSummary.ShouldBe(summary.Value);

        [Then("the preview marks the folder {} as {}")]
        public void ThenMarked(TextArg pattern, TextArg note) =>
            _vm.Preview.Single(r => r.Kind == "folder" && r.Pattern == pattern.Value).Note.ShouldBe(note.Value);

        [Given("the user file of the preset {} is read-only")]
        public void GivenUserReadOnly(TextArg preset) =>
            File.SetAttributes(Path.Combine(ctx.UserFolder, preset.Value! + ".json"), FileAttributes.ReadOnly);

        [When("the user clicks Update on the preset {}")]
        public Task WhenUpdate(TextArg preset) =>
            _vm.Presets.Single(p => p.Name == preset.Value).UpdateCommand.ExecuteAsync(preset.Value);

        [Then("the preset {} shows an update badge")]
        public void ThenBadge(TextArg preset) =>
            _vm.Presets.Single(p => p.Name == preset.Value).UpdateAvailable.ShouldBeTrue();

        [Then("the preset {} shows no update badge")]
        public void ThenNoBadge(TextArg preset) =>
            _vm.Presets.Single(p => p.Name == preset.Value).UpdateAvailable.ShouldBeFalse();

        [Then("the Settings tab shows the warning {}")]
        public void ThenWarning(TextArg warning) => _vm.Warnings.ShouldContain(warning.Value!);

        [Then("the Settings tab lists the preset {} as checked")]
        public void ThenListedChecked(TextArg preset) =>
            _vm.Presets.ShouldContain(p => p.Name == preset.Value && p.IsChecked);

        [Then("the .vtignore of {} was created")]
        public void ThenCreated(TextArg folder) => _vtIgnore.Received(1).Create(folder.Value!);

        [Then("the .vtignore was not created")]
        public void ThenNotCreated() => _vtIgnore.DidNotReceive().Create(Arg.Any<string>());

        [Then("the .vtignore of {} was opened")]
        public void ThenOpened(TextArg folder) => _shell.Received(1).OpenFile(Path.Combine(folder.Value!, ".vtignore"));

        [Then("the .vtignore was not opened")]
        public void ThenNotOpened() => _shell.DidNotReceive().OpenFile(Arg.Any<string>());
    }
}
