using System.Globalization;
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
        _folders = new FolderProfileViewModel(store, last, _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        _watched = new WatchedFolderService(_watcher, _files, _manager, new RecentFilesConfig(200, 30, "unused"),
            new WatchedFileFilter(null), TimeProvider.System, _folders, NullLogger<WatchedFolderService>.Instance);
        return new RecentFilesViewModel(_manager, _folders, _files, _shell, _dialogs, _dispatcher, _state, _watched, _time,
            NullLogger<RecentFilesViewModel>.Instance);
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
    public void Drop_ExistingFiles_OneBatchWithProfileFoldersAndOneRefresh()
    {
        var vm = Create();
        _files.AddFile(@"C:\d\a.md", Now, 5);
        _files.AddFile(@"C:\d\b.pdf", Now, 6);
        _reads = 0;

        vm.AddDroppedFiles(new[] { @"C:\d\a.md", @"C:\d\missing.md", @"C:\d\b.pdf" });

        var batch = _batches.Single();
        batch.Select(r => r.FilePath).ShouldBe(new[] { @"C:\d\a.md", @"C:\d\b.pdf" });
        batch[0].SourceFolders.ShouldBe(new[] { @"C:\b" });
        batch[1].FileType.ShouldBe(RecentFileType.Codebase_Pdf);
        batch[1].FileSizeBytes.ShouldBe(6);
        _reads.ShouldBe(1);
    }

    [Test]
    public void Drop_File_RegisteredWithCurrentTime()
    {
        _files.AddFile(@"C:\d\a.md", Now.AddDays(-3));
        var vm = Create();

        vm.AddDroppedFiles(new[] { @"C:\d\a.md" });

        _batches.ShouldHaveSingleItem().ShouldHaveSingleItem().GeneratedAtUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public void Drop_NoProfile_EmptySourceFolders()
    {
        var vm = Create();
        _folders.SelectedProfile = null;
        _files.AddFile(@"C:\d\a.md", Now);

        vm.AddDroppedFiles(new[] { @"C:\d\a.md" });

        _batches.Single().Single().SourceFolders.ShouldBeEmpty();
    }

    [Test]
    public void Drop_NothingExists_NoBatchNoRefresh()
    {
        var vm = Create();
        _reads = 0;

        vm.AddDroppedFiles(new[] { @"C:\d\missing.md" });

        _batches.ShouldBeEmpty();
        _reads.ShouldBe(0);
    }

    [Test]
    public void Drop_HiddenByFilter_StatusSaysSo()
    {
        var vm = CreateWithDropListing();
        vm.FilterText = "Alpha";

        vm.AddDroppedFiles(new[] { @"C:\d\a.md" });

        Names(vm).ShouldBe(new[] { "Alpha.md" });
        vm.StatusText.ShouldBe("1 of 4 files shown (1 added, hidden by the filter)");
    }

    [Test]
    public void Drop_Visible_PlainStatus()
    {
        var vm = CreateWithDropListing();

        vm.AddDroppedFiles(new[] { @"C:\d\a.md" });

        vm.StatusText.ShouldBe("4 files");
    }

    [Test]
    public void Drop_HiddenThenFilterChanges_PlainStatus()
    {
        var vm = CreateWithDropListing();
        vm.FilterText = "Alpha";
        vm.AddDroppedFiles(new[] { @"C:\d\a.md" });

        vm.FilterText = "";

        vm.StatusText.ShouldBe("4 files");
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
