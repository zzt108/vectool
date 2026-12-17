using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Core.Configuration;
using VecTool.Handlers;
using VecTool.RecentFiles;
using VecTool.Studio.Tests.Fakes;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class RecentFilesViewModelTests
{
    private static readonly DateTimeOffset Now = new(new DateTime(2026, 12, 16, 9, 5, 0, DateTimeKind.Local));

    private Dictionary<string, VectorStoreConfig> _profiles = null!;
    private List<RecentFileInfo> _listed = null!;
    private List<List<RecentFileRegistration>> _batches = null!;
    private IRecentFilesManager _manager = null!;
    private FakeWatchedFileSystem _files = null!;
    private readonly TimeProvider _time = new FixedTime();
    private FakeUiDispatcher _dispatcher = null!;
    private FakeBackgroundRunner _background = null!;
    private ILogger<RecentFilesViewModel> _vmLogger = NullLogger<RecentFilesViewModel>.Instance;
    private FakeFolderWatcher _watcher = null!;
    private IFileShellService _shell = null!;
    private IDialogService _dialogs = null!;
    private ShellState _state = null!;
    private FolderProfileViewModel _folders = null!;
    private WatchedFolderService _watched = null!;
    private int _reads;

    [SetUp]
    public void SetUp()
    {
        _profiles = new Dictionary<string, VectorStoreConfig>
        {
            ["Beta"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\b" } },
            ["All"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\all" } },
        };
        _listed = new List<RecentFileInfo>();
        _batches = new List<List<RecentFileRegistration>>();
        _reads = 0;
        _manager = Substitute.For<IRecentFilesManager>();
        _manager.GetRecentFiles().Returns(_ =>
        {
            _reads++;
            return _listed.ToList();
        });
        _manager.When(m => m.RegisterGeneratedFiles(Arg.Any<IEnumerable<RecentFileRegistration>>()))
            .Do(call => _batches.Add(call.Arg<IEnumerable<RecentFileRegistration>>().ToList()));
        _files = new FakeWatchedFileSystem();
        _dispatcher = new FakeUiDispatcher();
        _background = new FakeBackgroundRunner();
        _vmLogger = NullLogger<RecentFilesViewModel>.Instance;
        _watcher = new FakeFolderWatcher();
        _shell = Substitute.For<IFileShellService>();
        _dialogs = Substitute.For<IDialogService>();
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _state = new ShellState();
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    [TearDown]
    public void TearDown() => _watched?.Dispose();

    private RecentFilesViewModel Create()
    {
        var store = Substitute.For<IProfileStore>();
        store.LoadAll().Returns(_ => _profiles);
        store.CreateDefault().Returns(_ => new VectorStoreConfig());
        var last = Substitute.For<ILastSelectionService>();
        last.GetLastSelectedVectorStore().Returns("Beta");
        _folders = new FolderProfileViewModel(store, TestExclusions.Real(), last, _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        _watched = new WatchedFolderService(_watcher, _files, _manager, new RecentFilesConfig(200, 30, "unused"),
            new WatchedFileFilter(null), TimeProvider.System, _folders, NullLogger<WatchedFolderService>.Instance);
        return new RecentFilesViewModel(_manager, _folders, _files, _shell, _dialogs, _dispatcher, _background, _state, _watched, _time,
            _vmLogger);
    }

    private void Add(string path, string source, long size = 0, bool exists = true, RecentFileType type = RecentFileType.Unknown)
    {
        _listed.Add(new RecentFileInfo(path, Now, type, new List<string> { source }, size));
        if (exists)
        {
            _files.AddFile(path, Now, size);
        }
    }

    private RecentFilesViewModel CreateWithThree()
    {
        Add(@"C:\out\Alpha.md", @"C:\b");
        Add(@"C:\out\beta.md", @"C:\all");
        Add(@"C:\out\gone.md", @"C:\b", exists: false);
        return Create();
    }

    private static IEnumerable<string> Names(RecentFilesViewModel vm) => vm.Items.Select(i => i.FileName);

    // ---- List.NetworkRows

    private const string ShareRoot = @"\\srv\share";

    private void AddNetwork(string path, bool exists = true)
    {
        _files.NetworkRoots.Add(ShareRoot);
        Add(path, ShareRoot, exists: exists);
    }

    [Test]
    public void Rebuild_NetworkFile_ShownAsPresentWithoutFileExistsCall()
    {
        _background.Immediate = false;
        AddNetwork(@"\\srv\share\n.md", exists: false);
        _files.FileExistsCalls.Clear();

        var vm = Create();

        vm.Items.ShouldHaveSingleItem().Exists.ShouldBeTrue();
        _files.FileExistsCalls.ShouldNotContain(@"\\srv\share\n.md");
    }

    [Test]
    public void Rebuild_LocalFile_CheckedSynchronously()
    {
        var vm = CreateWithThree();

        _files.FileExistsCalls.ShouldContain(@"C:\out\Alpha.md");
        vm.Items.Single(i => i.FileName == "gone.md").Exists.ShouldBeFalse();
    }

    [Test]
    public void Rebuild_LocalAndNetwork_LocalCheckedNetworkAssumedPresent()
    {
        _background.Immediate = false;
        Add(@"C:\out\gone.md", @"C:\b", exists: false);
        AddNetwork(@"\\srv\share\n.md", exists: false);
        _files.FileExistsCalls.Clear();

        var vm = Create();

        _files.FileExistsCalls.ShouldBe(new[] { @"C:\out\gone.md" });
        vm.Items.Single(i => i.FileName == "gone.md").Exists.ShouldBeFalse();
        vm.Items.Single(i => i.FileName == "n.md").Exists.ShouldBeTrue();
    }

    private const string N1 = @"\\srv\share\n1.md";
    private const string N2 = @"\\srv\share\n2.md";

    private bool Shows(RecentFilesViewModel vm, string fileName) => vm.Items.Single(i => i.FileName == fileName).Exists;

    [Test]
    public void NetworkCheck_MissingFile_RowTurnsMissingAfterBackgroundRun()
    {
        _background.Immediate = false;
        AddNetwork(N1, exists: false);
        var vm = Create();
        Shows(vm, "n1.md").ShouldBeTrue();

        _background.RunAll();

        Shows(vm, "n1.md").ShouldBeFalse();
    }

    [Test]
    public void NetworkCheck_UnreachableShare_AllMissing_NoPerFileCallsAfterProbe()
    {
        _background.Immediate = false;
        AddNetwork(N1, exists: false);
        AddNetwork(N2, exists: false);
        var vm = Create();
        _files.FileExistsCalls.Clear();

        _background.RunAll();

        Shows(vm, "n1.md").ShouldBeFalse();
        Shows(vm, "n2.md").ShouldBeFalse();
        _files.FileExistsCalls.ShouldBe(new[] { N1 });
    }

    [Test]
    public void NetworkCheck_UnlistableRootButFirstFileExists_NotMarkedMissing()
    {
        _background.Immediate = false;
        AddNetwork(N1);
        AddNetwork(N2, exists: false);
        _files.UnlistableFolders.Add(ShareRoot);
        var vm = Create();

        _background.RunAll();

        Shows(vm, "n1.md").ShouldBeTrue();
        Shows(vm, "n2.md").ShouldBeFalse();
    }

    [Test]
    public void NetworkCheck_ResultsOfAnOlderCheck_AreIgnored()
    {
        _background.Immediate = false;
        _dispatcher.Immediate = false;
        AddNetwork(N1, exists: false);
        var vm = Create();
        _background.RunAll();            // check 1 finished, its result waits on the dispatcher
        _dispatcher.Immediate = true;
        vm.RequestRefresh();             // a newer rebuild starts check 2

        _dispatcher.RunAll();            // the posted result of check 1 arrives late

        Shows(vm, "n1.md").ShouldBeTrue();
        _background.RunAll();
        Shows(vm, "n1.md").ShouldBeFalse();
    }

    [Test]
    public void NetworkCheck_ResultsEqualToRows_NoRebuildNoSecondCheck()
    {
        _background.Immediate = false;
        AddNetwork(N1);
        var vm = Create();
        var changes = 0;
        vm.Items.CollectionChanged += (_, _) => changes++;

        _background.RunAll();

        changes.ShouldBe(0);
        _background.RunCount.ShouldBe(1);
    }

    [Test]
    public void NetworkCheck_ResultsWhileDragging_CacheWrittenRebuildDeferred()
    {
        _background.Immediate = false;
        AddNetwork(N1, exists: false);
        var vm = Create();
        vm.IsDragging = true;

        _background.RunAll();
        Shows(vm, "n1.md").ShouldBeTrue();

        vm.IsDragging = false;

        Shows(vm, "n1.md").ShouldBeFalse();
        _background.RunCount.ShouldBe(2);   // the rebuild after the drag starts one more check
        _background.RunAll();
        _background.RunCount.ShouldBe(2);   // which finds no difference and ends
    }

    [Test]
    public void NetworkCheck_CancelledByNewerRebuild_PostsNothing()
    {
        _background.Immediate = false;
        AddNetwork(N1, exists: false);
        var vm = Create();
        vm.RequestRefresh();
        var posts = _dispatcher.PostCount;

        _background.RunAll();               // check 1 (cancelled) then check 2

        (_dispatcher.PostCount - posts).ShouldBe(1);
    }

    [Test]
    public void NetworkCheck_WorkerThrows_WarningLoggedNothingPosted()
    {
        _background.Immediate = false;
        var logger = Substitute.For<ILogger<RecentFilesViewModel>>();
        _vmLogger = logger;
        AddNetwork(N1, exists: false);
        _files.ThrowingFiles.Add(N1);
        var vm = Create();
        var posts = _dispatcher.PostCount;

        Should.NotThrow(() => _background.RunAll());

        _dispatcher.PostCount.ShouldBe(posts);
        Shows(vm, "n1.md").ShouldBeTrue();
        logger.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)c.GetArguments()[0]! == LogLevel.Warning)
            .ShouldBe(1);
    }

    [Test]
    public void NetworkCheck_FileLeavesTheList_CacheEntryIsPruned()
    {
        _background.Immediate = false;
        AddNetwork(N1, exists: false);
        var vm = Create();
        _background.RunAll();
        Shows(vm, "n1.md").ShouldBeFalse();
        var entry = _listed.Single();
        _listed.Clear();
        vm.RequestRefresh();
        vm.Items.ShouldBeEmpty();

        _listed.Add(entry);
        vm.RequestRefresh();

        Shows(vm, "n1.md").ShouldBeTrue();   // assumed present again: the old "missing" entry is gone
    }

    // ---- List.Row

    [TestCase("hu-HU")]
    [TestCase("en-US")]
    public void Row_SizeAndDate_IndependentOfCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            Add(@"C:\out\x.md", @"C:\b", size: 1536);

            var row = Create().Items.Single();

            row.SizeText.ShouldBe("1.5 KB");
            row.GeneratedText.ShouldBe("2026-12-16 09:05");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Test]
    public void Row_UnknownType_MappedFromTheName()
    {
        Add(@"C:\out\x_plan.md", @"C:\b");

        var row = Create().Items.Single();

        row.TypeText.ShouldBe("Plan");
        row.DisplayType.ShouldBe(RecentFileType.Plan);
        row.Project.ShouldBe("Beta");
        row.Exists.ShouldBeTrue();
    }

    // ---- List.Filter

    [Test]
    public void Filter_Text_CaseInsensitiveOnFileName()
    {
        var vm = CreateWithThree();

        vm.FilterText = " ALPHA ";

        Names(vm).ShouldBe(new[] { "Alpha.md" });
        vm.StatusText.ShouldBe("1 files");
    }

    [Test]
    public void Filter_ProjectAndText_Combine()
    {
        var vm = CreateWithThree();

        vm.SelectedProjectFilter = Option(vm, "Beta");
        Names(vm).ShouldBe(new[] { "Alpha.md", "gone.md" });
        vm.FilterText = "gone";
        Names(vm).ShouldBe(new[] { "gone.md" });
        vm.FilterText = "";
        vm.SelectedProjectFilter = ProjectFilterOption.All;

        vm.StatusText.ShouldBe("3 files");
    }

    [Test]
    public void Filter_ProfileNamedAll_IsANormalEntry()
    {
        var vm = CreateWithThree();

        vm.SelectedProjectFilter = Option(vm, "All");

        Names(vm).ShouldBe(new[] { "beta.md" });
    }

    [Test]
    public void Filter_NullSelection_MeansAll()
    {
        var vm = CreateWithThree();
        vm.SelectedProjectFilter = Option(vm, "Beta");

        vm.SelectedProjectFilter = null;

        vm.SelectedProjectFilter.ShouldBe(ProjectFilterOption.All);
        vm.StatusText.ShouldBe("3 files");
    }

    // ---- List.ProjectFilters

    [Test]
    public async Task ProjectFilters_SelectedProjectLosesItsRows_BackToAll()
    {
        var vm = CreateWithThree();
        Displays(vm).ShouldBe(new[] { "All projects", "All", "Beta" });
        vm.SelectedProjectFilter = Option(vm, "Beta");

        await _folders.RemoveProfileCommand.ExecuteAsync(null);

        Displays(vm).ShouldBe(new[] { "All projects", "All" });
        vm.SelectedProjectFilter.ShouldBe(ProjectFilterOption.All);
    }

    [Test]
    public void ProjectFilters_OnlyProjectsWithRows_AllFirst()
    {
        var vm = CreateWithThree();

        vm.ProjectFilters[0].ShouldBe(ProjectFilterOption.All);
        vm.ProjectFilters.Skip(1).Select(o => o.Name).ShouldBe(new[] { "All", "Beta" });
    }

    [Test]
    public void ProjectFilters_ProfileNamedAllProjects_IsSeparateFromAll()
    {
        ProjectFilterOption.For("All projects").ShouldNotBe(ProjectFilterOption.All);
        ProjectFilterOption.All.Name.ShouldBeNull();
    }

    private static ProjectFilterOption Option(RecentFilesViewModel vm, string name) =>
        vm.ProjectFilters.Single(o => o.Name == name);

    private static string[] Displays(RecentFilesViewModel vm) =>
        vm.ProjectFilters.Select(o => o.Display).ToArray();

    // ---- List.Refresh

    [Test]
    public void Refresh_BusyEnds_OneRefresh()
    {
        Create();
        _reads = 0;

        _state.IsBusy = true;
        _state.StatusText = "working";
        _state.ProgressValue = 1;
        _reads.ShouldBe(0);
        _state.IsBusy = false;

        _reads.ShouldBe(1);
    }

    [Test]
    public async Task Refresh_FilesRegistered_PostedViaDispatcher()
    {
        _profiles["Beta"].WatchedFolders.Add(@"C:\w");
        _files.AddFile(@"C:\w\a.md", DateTimeOffset.UtcNow);
        Create();
        _dispatcher.Immediate = false;
        _reads = 0;

        _watched.Start();
        await _watched.WhenIdleAsync();

        _dispatcher.PostCount.ShouldBe(1);
    }

    [Test]
    public void Refresh_TwoQuickRequests_OneRebuild()
    {
        var vm = Create();
        _dispatcher.Immediate = false;
        _reads = 0;

        vm.RequestRefresh();
        vm.RequestRefresh();
        _dispatcher.RunAll();

        _reads.ShouldBe(1);
    }

    [Test]
    public void Refresh_KeepsTheSelectedPaths()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[1];
        vm.SelectedRows = new[] { vm.Items[0], vm.Items[1] };
        var restored = 0;
        vm.SelectionRestored += (_, _) => restored++;

        vm.RefreshCommand.Execute(null);

        vm.SelectedItem.ShouldNotBeNull().ShouldBeSameAs(vm.Items[1]);
        vm.SelectedRows.ShouldBe(new[] { vm.Items[0], vm.Items[1] });
        restored.ShouldBe(1);
    }

    [Test]
    public void Refresh_WhileDragging_DeferredUntilItEnds()
    {
        var vm = Create();
        _reads = 0;
        vm.IsDragging = true;

        vm.RequestRefresh();
        _reads.ShouldBe(0);
        vm.IsDragging = false;

        _reads.ShouldBe(1);
    }

    // ---- List.Commands

    [Test]
    public void Commands_NoSelection_Disabled()
    {
        var vm = CreateWithThree();

        vm.OpenFileCommand.CanExecute(null).ShouldBeFalse();
        vm.ShowInExplorerCommand.CanExecute(null).ShouldBeFalse();
        vm.CopyPathCommand.CanExecute(null).ShouldBeFalse();
        vm.RemoveCommand.CanExecute(null).ShouldBeFalse();
    }

    [Test]
    public void Commands_MissingFileSelected_OnlyOpenDisabled()
    {
        var vm = CreateWithThree();

        vm.SelectedItem = vm.Items.Single(i => !i.Exists);

        vm.OpenFileCommand.CanExecute(null).ShouldBeFalse();
        vm.RemoveCommand.CanExecute(null).ShouldBeTrue();
    }

    [Test]
    public async Task Commands_Open_Exists_ShellCalled()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];

        await vm.OpenFileCommand.ExecuteAsync(null);

        _shell.Received(1).OpenFile(@"C:\out\Alpha.md");
    }

    [Test]
    public async Task Commands_Open_GoneMeanwhile_WarnsWithoutShellCall()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];
        _files.Delete(@"C:\out\Alpha.md");

        await vm.OpenFileCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("File Not Found", "File not found:\n" + @"C:\out\Alpha.md", MessageType.Warning);
        _shell.DidNotReceive().OpenFile(Arg.Any<string>());
    }

    [Test]
    public async Task Commands_Open_ShellThrows_Error()
    {
        _shell.When(s => s.OpenFile(Arg.Any<string>())).Do(_ => throw new InvalidOperationException("boom"));
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];

        await vm.OpenFileCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Error", "Failed to open file:\nboom", MessageType.Error);
    }

    [Test]
    public async Task Commands_OpenWith_Exists_ShellCalledOnce()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];

        await vm.OpenWithCommand.ExecuteAsync(null);

        _shell.Received(1).OpenWith(@"C:\out\Alpha.md");
    }

    [Test]
    public async Task Commands_OpenWith_GoneMeanwhile_WarnsWithoutShellCall()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];
        _files.Delete(@"C:\out\Alpha.md");

        await vm.OpenWithCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("File Not Found", "File not found:\n" + @"C:\out\Alpha.md", MessageType.Warning);
        _shell.DidNotReceive().OpenWith(Arg.Any<string>());
    }

    [Test]
    public void Commands_OpenWith_NoSelection_CannotExecute()
    {
        var vm = CreateWithThree();

        vm.OpenWithCommand.CanExecute(null).ShouldBeFalse();
    }

    [Test]
    public async Task Commands_ShowInExplorer_DirectoryExists_ShellCalled()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];

        await vm.ShowInExplorerCommand.ExecuteAsync(null);

        _shell.Received(1).ShowInExplorer(@"C:\out\Alpha.md");
    }

    [Test]
    public async Task Commands_ShowInExplorer_DirectoryMissing_Warns()
    {
        Add(@"C:\nowhere\x.md", @"C:\b", exists: false);
        var vm = Create();
        vm.SelectedItem = vm.Items[0];

        await vm.ShowInExplorerCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync("Directory Not Found", "Directory not found:\n" + @"C:\nowhere", MessageType.Warning);
        _shell.DidNotReceive().ShowInExplorer(Arg.Any<string>());
    }

    [Test]
    public async Task Commands_CopyPath_CopiesTheFullPath()
    {
        var vm = CreateWithThree();
        vm.SelectedItem = vm.Items[0];

        await vm.CopyPathCommand.ExecuteAsync(null);

        await _shell.Received(1).CopyTextAsync(@"C:\out\Alpha.md");
    }

    [Test]
    public async Task Commands_Remove_RemovedAndRefreshed()
    {
        var vm = CreateWithThree();
        _manager.When(m => m.RemoveFile(Arg.Any<string>()))
            .Do(call => _listed.RemoveAll(f => f.FilePath == call.Arg<string>()));
        vm.SelectedItem = vm.Items[0];

        await vm.RemoveCommand.ExecuteAsync(null);

        _manager.Received(1).RemoveFile(@"C:\out\Alpha.md");
        Names(vm).ShouldBe(new[] { "beta.md", "gone.md" });
    }

    [Test]
    public async Task Commands_Remove_MultipleSelected_RemovesAll()
    {
        var vm = CreateWithThree();
        _manager.When(m => m.RemoveFile(Arg.Any<string>()))
            .Do(call => _listed.RemoveAll(f => f.FilePath == call.Arg<string>()));
        vm.SelectedItem = vm.Items[0];
        vm.SelectedRows = new[] { vm.Items[0], vm.Items[1] };
        _manager.ClearReceivedCalls();

        await vm.RemoveCommand.ExecuteAsync(null);

        _manager.Received(1).RemoveFile(@"C:\out\Alpha.md");
        _manager.Received(1).RemoveFile(@"C:\out\beta.md");
        _manager.Received(1).GetRecentFiles();
        Names(vm).ShouldBe(new[] { "gone.md" });
    }

    [Test]
    public async Task Commands_Remove_FailsMidLoop_RefreshesAndShowsError()
    {
        var vm = CreateWithThree();
        _manager.When(m => m.RemoveFile(@"C:\out\Alpha.md"))
            .Do(call => _listed.RemoveAll(f => f.FilePath == call.Arg<string>()));
        _manager.When(m => m.RemoveFile(@"C:\out\beta.md")).Do(_ => throw new IOException("boom"));
        vm.SelectedItem = vm.Items[0];
        vm.SelectedRows = new[] { vm.Items[0], vm.Items[1] };
        _manager.ClearReceivedCalls();

        await vm.RemoveCommand.ExecuteAsync(null);

        _manager.Received(1).GetRecentFiles();
        await _dialogs.Received(1).ShowMessageAsync("Error", "Failed to remove file from list:\nboom", MessageType.Error);
        Names(vm).ShouldBe(new[] { "beta.md", "gone.md" });
    }

    // ---- List.Drop

    [Test]
    public async Task Drop_ExistingFiles_OneBatchWithProfileFoldersAndOneRefresh()
    {
        var vm = Create();
        _files.AddFile(@"C:\d\a.md", Now, 5);
        _files.AddFile(@"C:\d\b.pdf", Now, 6);
        _reads = 0;

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md", @"C:\d\missing.md", @"C:\d\b.pdf" });

        var batch = _batches.Single();
        batch.Select(r => r.FilePath).ShouldBe(new[] { @"C:\d\a.md", @"C:\d\b.pdf" });
        batch[0].SourceFolders.ShouldBe(new[] { @"C:\b" });
        batch[1].FileType.ShouldBe(RecentFileType.Codebase_Pdf);
        batch[1].FileSizeBytes.ShouldBe(6);
        _reads.ShouldBe(1);
    }

    [Test]
    public async Task Drop_File_RegisteredWithCurrentTime()
    {
        _files.AddFile(@"C:\d\a.md", Now.AddDays(-3));
        var vm = Create();

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        _batches.ShouldHaveSingleItem().ShouldHaveSingleItem().GeneratedAtUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task Drop_NoProfile_EmptySourceFolders()
    {
        var vm = Create();
        _folders.SelectedProfile = null;
        _files.AddFile(@"C:\d\a.md", Now);

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        _batches.Single().Single().SourceFolders.ShouldBeEmpty();
    }

    [Test]
    public async Task Drop_NothingExists_NoBatchNoRefresh()
    {
        var vm = Create();
        _reads = 0;

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\missing.md" });

        _batches.ShouldBeEmpty();
        _reads.ShouldBe(0);
    }

    [Test]
    public async Task Drop_HiddenByFilter_StatusSaysSo()
    {
        var vm = CreateWithDropListing();
        vm.FilterText = "Alpha";

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        Names(vm).ShouldBe(new[] { "Alpha.md" });
        vm.StatusText.ShouldBe("1 of 4 files shown (1 added, hidden by the filter)");
    }

    [Test]
    public async Task Drop_Visible_PlainStatus()
    {
        var vm = CreateWithDropListing();

        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        vm.StatusText.ShouldBe("4 files");
    }

    [Test]
    public async Task Drop_HiddenThenFilterChanges_PlainStatus()
    {
        var vm = CreateWithDropListing();
        vm.FilterText = "Alpha";
        await vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        vm.FilterText = "";

        vm.StatusText.ShouldBe("4 files");
    }

    [Test]
    public async Task Drop_SaveFails_TaskCompletesOnlyAfterErrorDialogCloses()
    {
        var vm = Create();
        _files.AddFile(@"C:\d\a.md", Now, 5);
        _manager.When(m => m.RegisterGeneratedFiles(Arg.Any<IEnumerable<RecentFileRegistration>>()))
            .Do(_ => throw new IOException("boom"));
        var dialogClosed = new TaskCompletionSource();
        _dialogs.ShowMessageAsync("Error", "Failed to add files to the list:\nboom", MessageType.Error)
            .Returns(dialogClosed.Task);

        var drop = vm.AddDroppedFilesAsync(new[] { @"C:\d\a.md" });

        drop.IsCompleted.ShouldBeFalse();
        dialogClosed.SetResult();
        await drop;
        drop.IsCompletedSuccessfully.ShouldBeTrue();
    }

    /// <summary>Three listed rows; a registered batch shows up in the list.</summary>
    private RecentFilesViewModel CreateWithDropListing()
    {
        var vm = CreateWithThree();
        _manager.When(m => m.RegisterGeneratedFiles(Arg.Any<IEnumerable<RecentFileRegistration>>()))
            .Do(call => _listed.AddRange(call.Arg<IEnumerable<RecentFileRegistration>>()
                .Select(r => new RecentFileInfo(r.FilePath, Now, r.FileType, r.SourceFolders.ToList(), r.FileSizeBytes))));
        _files.AddFile(@"C:\d\a.md", Now, 5);
        return vm;
    }

    // ---- List.DragPaths

    [Test]
    public void DragPaths_OnlyExistingRows()
    {
        var vm = CreateWithThree();

        vm.GetDragPaths(vm.Items).ShouldBe(new[] { @"C:\out\Alpha.md", @"C:\out\beta.md" });
    }
}
