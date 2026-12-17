using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Handlers;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ActionsViewModelTests
{
    private IDialogService _dialogs = null!;
    private IHandlerFactory _factory = null!;
    private IMarkdownExporter _mdExporter = null!;
    private IOutputPathSuggester _paths = null!;
    private ISolutionFinder _solutions = null!;
    private IProfileStore _store = null!;
    private ShellState _state = null!;
    private VectorStoreConfig _config = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogs = Substitute.For<IDialogService>();
        _factory = Substitute.For<IHandlerFactory>();
        _mdExporter = Substitute.For<IMarkdownExporter>();
        _factory.CreateMarkdownExporter().Returns(_mdExporter);
        _paths = Substitute.For<IOutputPathSuggester>();
        _paths.SuggestAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>(), Arg.Any<RecentFileType>(), Arg.Any<string>()).Returns(@"C:\out\p_main.md");
        _paths.GetBranchNameAsync(Arg.Any<VectorStoreConfig>()).Returns("main");
        _solutions = Substitute.For<ISolutionFinder>();
        _store = Substitute.For<IProfileStore>();
        _config = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\r" } };
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig> { ["p"] = _config });
        _store.CreateDefault().Returns(_ => new VectorStoreConfig());
        _state = new ShellState();
    }

    // The folder ViewModel reads the selected profile in its constructor: set the config first.
    private ActionsViewModel Create(out FolderProfileViewModel folders)
    {
        folders = new FolderProfileViewModel(_store, TestExclusions.Identity(), Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        var runner = new ActionRunner(folders, _state, _dialogs, NullLogger<ActionRunner>.Instance);
        return new ActionsViewModel(runner, folders, _state, _dialogs, _factory, _paths, _solutions);
    }

    private ActionsViewModel Create(bool withFolders = true)
    {
        if (!withFolders)
        {
            _config.FolderPaths = new List<string>();
        }
        var folders = new FolderProfileViewModel(_store, TestExclusions.Identity(), Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        var runner = new ActionRunner(folders, _state, _dialogs, NullLogger<ActionRunner>.Instance);
        return new ActionsViewModel(runner, folders, _state, _dialogs, _factory, _paths, _solutions);
    }

    private void PickSaveReturns(string? path) =>
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns(path);

    // ---- Convert to Markdown ----

    [Test]
    public async Task ConvertToMd_NoFolders_WarnsAndDoesNotPick()
    {
        var vm = Create(withFolders: false);

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "Please select one or more folders first.", MessageType.Warning);
        await _dialogs.DidNotReceive().PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>());
    }

    [Test]
    public async Task ConvertToMd_PickerCancelled_ExporterNotCreated()
    {
        PickSaveReturns(null);
        var vm = Create();

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        _factory.DidNotReceive().CreateMarkdownExporter();
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task ConvertToMd_PathChosen_ExportsAndShowsPath()
    {
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), @"C:\out\p_main.md", Arg.Any<IReadOnlyList<FileFilter>>()).Returns(@"C:\out\x.md");
        var vm = Create();

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        await _mdExporter.Received(1).ExportAsync(@"C:\out\x.md", _config);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains(@"C:\out\x.md")), MessageType.Information);
    }

    [Test]
    public async Task ConvertToMd_PathChosen_IsBusyDuringExportAndNotAfter()
    {
        PickSaveReturns(@"C:\out\x.md");
        var busyDuringExport = false;
        _mdExporter.ExportAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>())
            .Returns(_ =>
            {
                busyDuringExport = _state.IsBusy;
                return Task.CompletedTask;
            });
        var vm = Create();

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        busyDuringExport.ShouldBeTrue();
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task Convert_IsBusyDuringSaveDialog()
    {
        var busyDuringDialog = false;
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>())
            .Returns(_ =>
            {
                busyDuringDialog = _state.IsBusy;
                return Task.FromResult<string?>(null);
            });
        var vm = Create();

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        busyDuringDialog.ShouldBeTrue();
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task ConvertToMd_ExporterThrows_ErrorShownAndNotBusy()
    {
        PickSaveReturns(@"C:\out\x.md");
        _mdExporter.ExportAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>()).ThrowsAsync(new IOException("boom"));
        var vm = Create();

        await vm.ConvertToMarkdownCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("boom")), MessageType.Error);
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public void ConvertToMd_WhileBusy_CannotExecute()
    {
        var vm = Create();
        vm.ConvertToMarkdownCommand.CanExecute(null).ShouldBeTrue();

        _state.IsBusy = true;

        vm.ConvertToMarkdownCommand.CanExecute(null).ShouldBeFalse();
    }

    // ---- Get Git Changes ----

    [Test]
    public async Task GitChanges_Cancel_NothingExported()
    {
        PickSaveReturns(null);
        var git = Substitute.For<IGitChangesExporter>();
        _factory.CreateGitChangesExporter().Returns(git);
        var vm = Create();

        await vm.GetGitChangesCommand.ExecuteAsync(null);

        await git.DidNotReceive().ExportAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task GitChanges_Success_BothPathsInMessage_MdPathInSameDirectory()
    {
        _paths.SuggestAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>(), RecentFileType.Codebase_Md, Arg.Any<string>()).Returns(@"C:\gen\p_main_codebase.md");
        PickSaveReturns(@"D:\x\git.md");
        var git = Substitute.For<IGitChangesExporter>();
        _factory.CreateGitChangesExporter().Returns(git);
        var vm = Create();

        await vm.GetGitChangesCommand.ExecuteAsync(null);

        await git.Received(1).ExportAsync(@"D:\x\git.md", @"D:\x\p_main_codebase.md", _config);
        await _dialogs.Received(1).ShowMessageAsync("Success",
            Arg.Is<string>(m => m.Contains(@"D:\x\git.md") && m.Contains(@"D:\x\p_main_codebase.md")), MessageType.Information);
    }

    // ---- File Size Summary ----

    [Test]
    public async Task FileSize_Success_ExportsWithPickedPath()
    {
        PickSaveReturns(@"D:\x\size.md");
        var exporter = Substitute.For<IFileSizeSummaryExporter>();
        _factory.CreateFileSizeSummaryExporter().Returns(exporter);
        var vm = Create();

        await vm.FileSizeSummaryCommand.ExecuteAsync(null);

        await exporter.Received(1).ExportAsync(@"D:\x\size.md", _config);
        await _dialogs.Received(1).ShowMessageAsync("Success", Arg.Is<string>(m => m.Contains(@"D:\x\size.md")), MessageType.Information);
    }

    // ---- Run Tests ----

    private ITestRunner SetUpTestRunner()
    {
        var runner = Substitute.For<ITestRunner>();
        _factory.CreateTestRunner(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>()).Returns(runner);
        return runner;
    }

    [Test]
    public async Task RunTests_BranchWithSlash_PassesSanitizedName()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln" });
        _paths.GetBranchNameAsync(_config).Returns("feature/x");
        PickSaveReturns(@"D:\out\t.md");
        var runner = SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _factory.Received(1).CreateTestRunner(@"C:\r\a.sln", @"D:\out\t.md", "feature_x", "p", _config);
        await runner.Received(1).RunAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunTests_NoSolution_PickerStartsInFirstFolder()
    {
        _solutions.Find(_config).Returns(Array.Empty<string>());
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns((string?)null);
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        await _dialogs.Received(1).PickOpenFileAsync("Select Solution File", @"C:\r\x.sln", Arg.Any<IReadOnlyList<FileFilter>>());
        await _dialogs.DidNotReceive().ShowMessageAsync("Solution Not Found", Arg.Any<string>(), Arg.Any<MessageType>());
        _factory.DidNotReceive().CreateTestRunner(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
    }

    [Test]
    public async Task RunTests_PickedFile_IsStoredInTheProfile()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln", @"C:\r\b.sln" });
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns(@"C:\r\b.sln");
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _config.TestSolution.ShouldBe(@"C:\r\b.sln");
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task RunTests_OneSolution_NothingStored()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln" });
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _config.TestSolution.ShouldBeNull();
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task RunTests_PickerCancel_NothingStored()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln", @"C:\r\b.sln" });
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns((string?)null);
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        await _dialogs.Received(1).PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>());
        await _dialogs.DidNotReceive().ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), MessageType.Error);
        _config.TestSolution.ShouldBeNull();
    }

    [Test]
    public async Task RunTests_RememberedSolutionExists_RunsItWithoutPicker()
    {
        _config.TestSolution = @"C:\r\b.sln";
        _solutions.Exists(@"C:\r\b.sln").Returns(true);
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _factory.Received(1).CreateTestRunner(@"C:\r\b.sln", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
        await _dialogs.DidNotReceive().PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>());
    }

    [TestCase(@"C:\r\gone.sln")]
    [TestCase(" ")]
    public async Task RunTests_RememberedSolutionMissingOrBlank_FallsBackToDiscovery(string remembered)
    {
        _config.TestSolution = remembered;
        _solutions.Find(Arg.Any<VectorStoreConfig>()).Returns(new[] { @"C:\r\a.sln" });
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _factory.Received(1).CreateTestRunner(@"C:\r\a.sln", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
    }

    [Test]
    public async Task RunTests_ProfileSwitchedDuringPick_StoresInTheStartProfile()
    {
        var other = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\o" } };
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig> { ["p"] = _config, ["q"] = other });
        _solutions.Find(Arg.Any<VectorStoreConfig>()).Returns(new[] { @"C:\r\a.sln", @"C:\r\b.sln" });
        var vm = Create(out var folders);
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns(_ =>
        {
            folders.SelectedProfile = "q";
            return @"C:\r\b.sln";
        });
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _config.TestSolution.ShouldBe(@"C:\r\b.sln");
        other.TestSolution.ShouldBeNull();
    }

    [Test]
    public async Task RunTests_OneSolution_NoPicker()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln" });
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        await _dialogs.DidNotReceive().PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>());
    }

    [Test]
    public async Task RunTests_ManySolutions_UsesPickedFile()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln", @"C:\r\b.sln" });
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), @"C:\r\a.sln", Arg.Any<IReadOnlyList<FileFilter>>()).Returns(@"C:\r\b.sln");
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner();
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _factory.Received(1).CreateTestRunner(@"C:\r\b.sln", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
    }

    [Test]
    public async Task RunTests_PickerCancel_NothingRuns()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln", @"C:\r\b.sln" });
        _dialogs.PickOpenFileAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns((string?)null);
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        _factory.DidNotReceive().CreateTestRunner(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
        await _dialogs.DidNotReceive().PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>());
    }

    [Test]
    public async Task RunTests_Throws_ShowsTestError()
    {
        _solutions.Find(_config).Returns(new[] { @"C:\r\a.sln" });
        PickSaveReturns(@"D:\out\t.md");
        SetUpTestRunner().RunAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("boom"));
        var vm = Create();

        await vm.RunTestsCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Test Error", "Test execution failed: boom", MessageType.Error);
        _state.IsBusy.ShouldBeFalse();
    }

    // ---- Repomix ----

    private IRepomixExporter SetUpRepomix(RepomixResult? result)
    {
        var exporter = Substitute.For<IRepomixExporter>();
        exporter.ExportAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>(), Arg.Any<RepomixOptions>(), Arg.Any<CancellationToken>()).Returns(result);
        _factory.CreateRepomixExporter().Returns(exporter);
        return exporter;
    }

    [Test]
    public async Task Repomix_Normal_UsesDefaultOptions_EmptySuffix()
    {
        PickSaveReturns(@"D:\out\r.xml");
        var exporter = SetUpRepomix(null);
        var vm = Create();

        await vm.ExportRepomixCommand.ExecuteAsync(null);

        await _paths.Received(1).SuggestAsync("p", _config, RecentFileType.Repomix_Xml, "");
        await exporter.Received(1).ExportAsync(@"C:\r", @"D:\out\r.xml", _config, new RepomixOptions(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Repomix_Lean_UsesLeanOptions_LeanSuffix()
    {
        PickSaveReturns(@"D:\out\r.xml");
        var exporter = SetUpRepomix(null);
        var vm = Create();

        await vm.ExportRepomixLeanCommand.ExecuteAsync(null);

        await _paths.Received(1).SuggestAsync("p", _config, RecentFileType.Repomix_Xml, "_lean");
        await exporter.Received(1).ExportAsync(@"C:\r", @"D:\out\r.xml", _config, RepomixOptions.Lean, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Repomix_NullResult_NoMessage()
    {
        PickSaveReturns(@"D:\out\r.xml");
        SetUpRepomix(null);
        var vm = Create();

        await vm.ExportRepomixCommand.ExecuteAsync(null);

        await _dialogs.DidNotReceive().ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<MessageType>());
    }

    [TestCase(1234)]
    [TestCase(null)]
    public async Task Repomix_Success_MessageHasPathAndTokens(int? tokens)
    {
        // Same culture formatting as production (N0 of the current culture).
        var expected = tokens is { } n ? $"~{n:N0} tokens" : "token count unknown";
        PickSaveReturns(@"D:\out\r.xml");
        SetUpRepomix(new RepomixResult(@"D:\out\r.xml", tokens));
        var vm = Create();

        await vm.ExportRepomixCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Success",
            Arg.Is<string>(m => m.Contains(@"D:\out\r.xml") && m.Contains(expected)), MessageType.Information);
    }

    [Test]
    public async Task Repomix_Cancel_NothingExported()
    {
        PickSaveReturns(null);
        var exporter = SetUpRepomix(null);
        var vm = Create();

        await vm.ExportRepomixCommand.ExecuteAsync(null);

        await exporter.DidNotReceive().ExportAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>(), Arg.Any<RepomixOptions>(), Arg.Any<CancellationToken>());
    }

    // ---- Handoff / Overview ----

    private IHandoffPackService SetUpHandoff(string? repoRoot = @"C:\r", string branch = "feature/x")
    {
        var service = Substitute.For<IHandoffPackService>();
        service.ResolveRepoRootAsync(Arg.Any<string>()).Returns(repoRoot);
        service.FindActiveFeatureFolder(Arg.Any<string>()).Returns(@"C:\r\.doc\f");
        service.BuildAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>()).Returns(new RepomixResult(@"D:\out\h.xml", 10));
        service.BuildOverviewAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>()).Returns(new RepomixResult(@"D:\out\o.xml", 10));
        _factory.CreateHandoffPackService(Arg.Any<string>()).Returns(service);
        _paths.GetBranchNameAsync(Arg.Any<VectorStoreConfig>()).Returns(branch);
        return service;
    }

    [Test]
    public async Task Handoff_NoRepoRoot_Stops()
    {
        SetUpHandoff(repoRoot: null);
        var vm = Create();

        await vm.LlmHandoffPackCommand.ExecuteAsync(null);

        await _dialogs.DidNotReceive().PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>());
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task Handoff_FolderCancel_Stops()
    {
        var service = SetUpHandoff();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();

        await vm.LlmHandoffPackCommand.ExecuteAsync(null);

        await service.DidNotReceive().BuildAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<VectorStoreConfig>());
    }

    [TestCase("master")]
    [TestCase("main")]
    public async Task Handoff_OnMaster_AddsBaseBranchNote(string branch)
    {
        SetUpHandoff(branch: branch);
        _dialogs.PickFolderAsync(Arg.Any<string>(), @"C:\r\.doc\f").Returns(@"C:\r\.doc\f");
        PickSaveReturns(@"D:\out\h.xml");
        var vm = Create();

        await vm.LlmHandoffPackCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Success", Arg.Is<string>(m => m.Contains("You are on the base branch")), MessageType.Information);
    }

    [Test]
    public async Task Handoff_OnFeatureBranch_NoNote()
    {
        SetUpHandoff();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r\.doc\f");
        PickSaveReturns(@"D:\out\h.xml");
        var vm = Create();

        await vm.LlmHandoffPackCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Success", Arg.Is<string>(m => !m.Contains("base branch")), MessageType.Information);
    }

    [Test]
    public async Task Handoff_Success_HasSecretsFooter()
    {
        var service = SetUpHandoff();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r\.doc\f");
        PickSaveReturns(@"D:\out\h.xml");
        var vm = Create();

        await vm.LlmHandoffPackCommand.ExecuteAsync(null);

        await service.Received(1).BuildAsync(@"C:\r", @"C:\r\.doc\f", @"D:\out\h.xml", Arg.Any<VectorStoreConfig>());
        await _dialogs.Received(1).ShowMessageAsync("Success", Arg.Is<string>(m => m.EndsWith("Check the pack for secrets before uploading it.")), MessageType.Information);
        await _paths.Received().SuggestAsync("p", _config, RecentFileType.Repomix_Xml, "_handoff");
    }

    [Test]
    public async Task Overview_Success_UsesOverviewSuffix()
    {
        var service = SetUpHandoff();
        PickSaveReturns(@"D:\out\o.xml");
        var vm = Create();

        await vm.LlmProjectOverviewCommand.ExecuteAsync(null);

        await _paths.Received(1).SuggestAsync("p", _config, RecentFileType.Repomix_Xml, "_overview");
        await service.Received(1).BuildOverviewAsync(@"C:\r", @"D:\out\o.xml", Arg.Any<VectorStoreConfig>());
        await _dialogs.Received(1).ShowMessageAsync("Success", Arg.Is<string>(m => m.Contains(@"D:\out\o.xml")), MessageType.Information);
    }

    // ---- Busy ----

    [Test]
    public void Commands_DisabledWhileBusy()
    {
        var vm = Create();
        var commands = new System.Windows.Input.ICommand[]
        {
            vm.ConvertToMarkdownCommand, vm.GetGitChangesCommand, vm.FileSizeSummaryCommand, vm.RunTestsCommand,
            vm.ExportRepomixCommand, vm.ExportRepomixLeanCommand, vm.LlmHandoffPackCommand, vm.LlmProjectOverviewCommand,
        };
        commands.ShouldAllBe(c => c.CanExecute(null));

        _state.IsBusy = true;

        commands.ShouldAllBe(c => !c.CanExecute(null));
    }
}
