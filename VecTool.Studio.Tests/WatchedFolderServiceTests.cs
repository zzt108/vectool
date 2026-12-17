using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.Tests.Fakes;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.RecentFiles.IO;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class WatchedFolderServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private Dictionary<string, VectorStoreConfig> _profiles = null!;
    private FakeFolderWatcher _watcher = null!;
    private FakeWatchedFileSystem _files = null!;
    private IRecentFilesManager _manager = null!;
    private List<RecentFileInfo> _listed = null!;
    private List<List<RecentFileRegistration>> _batches = null!;
    private IDialogService _dialogs = null!;
    private FolderProfileViewModel _vm = null!;
    private WatchedFolderService? _service;
    private int _registeredEvents;

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [SetUp]
    public void SetUp()
    {
        _profiles = new Dictionary<string, VectorStoreConfig>
        {
            ["A"] = new VectorStoreConfig { WatchedFolders = new List<string> { @"C:\w" } },
        };
        _watcher = new FakeFolderWatcher();
        _files = new FakeWatchedFileSystem();
        _files.Folders.Add(@"C:\w");
        _listed = new List<RecentFileInfo>();
        _batches = new List<List<RecentFileRegistration>>();
        _manager = Substitute.For<IRecentFilesManager>();
        _manager.GetRecentFiles().Returns(_ => _listed);
        _manager.When(m => m.RegisterGeneratedFiles(Arg.Any<IEnumerable<RecentFileRegistration>>()))
            .Do(call => _batches.Add(call.Arg<IEnumerable<RecentFileRegistration>>().ToList()));
        _dialogs = Substitute.For<IDialogService>();
        _registeredEvents = 0;
    }

    [TearDown]
    public void TearDown() => _service?.Dispose();

    private static readonly AsyncLocal<string?> CallerMarker = new();

    // ---- Watch.Worker: the caller's async context (LogCtx scope) does not flow into the worker.

    [Test]
    public async Task Worker_DoesNotInheritCallerAsyncContext()
    {
        string? seen = "not called";
        _manager.GetRecentFiles().Returns(_ =>
        {
            seen = CallerMarker.Value;
            return _listed;
        });
        CallerMarker.Value = "caller scope";

        _service = Create();
        _service.Start();
        await _service.WhenIdleAsync();

        seen.ShouldBeNull();
    }

    private async Task<WatchedFolderService> StartAsync(int maxCount = 200, int retentionDays = 30)
    {
        var service = Create(maxCount, retentionDays);
        service.Start();
        await service.WhenIdleAsync();
        return service;
    }

    private WatchedFolderService Create(int maxCount = 200, int retentionDays = 30)
    {
        var store = Substitute.For<IProfileStore>();
        store.LoadAll().Returns(_ => _profiles);
        store.CreateDefault().Returns(_ => new VectorStoreConfig());
        _vm = new FolderProfileViewModel(store, TestExclusions.Real(), Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        _service = new WatchedFolderService(
            _watcher,
            _files,
            _manager,
            new RecentFilesConfig(maxCount, retentionDays, "unused"),
            new WatchedFileFilter(null),
            new FixedTime(),
            _vm,
            NullLogger<WatchedFolderService>.Instance);
        _service.FilesRegistered += (_, _) => _registeredEvents++;
        return _service;
    }

    private async Task AddWatchedAsync(string folder)
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(folder);
        await _vm.AddWatchedFolderCommand.ExecuteAsync(null);
    }

    private async Task RemoveWatchedAsync(string folder)
    {
        _vm.SelectedWatchedFolder = folder;
        await _vm.RemoveWatchedFolderCommand.ExecuteAsync(null);
    }

    private IEnumerable<string> Registered => _batches.SelectMany(b => b).Select(r => r.FilePath);

    private static RecentFileInfo Listed(string path, DateTimeOffset at, RecentFileType type = RecentFileType.Unknown, params string[] sources) =>
        new(path, at, type, sources.ToList(), 0);

    private async Task ChangeAsync(WatchedFolderService service, params string[] paths)
    {
        _watcher.Raise(paths);
        await service.WhenIdleAsync();
    }

    // ---- Watch.Folders

    [Test]
    public async Task Folders_Start_WatchesDistinctExistingUnion()
    {
        _profiles["B"] = new VectorStoreConfig { WatchedFolders = new List<string> { @"c:\W\", @"C:\v", @"C:\missing" } };
        _files.Folders.Add(@"C:\v");

        await StartAsync();

        _watcher.Watched.Single().ShouldBe(new[] { @"C:\w", @"C:\v" }, ignoreOrder: true);
    }

    [Test]
    public async Task Folders_TwoQuickChanges_LastUnionWins()
    {
        _files.Folders.Add(@"C:\v");
        _files.Folders.Add(@"C:\u");
        var service = await StartAsync();

        await AddWatchedAsync(@"C:\v");
        await AddWatchedAsync(@"C:\u");
        await service.WhenIdleAsync();

        _watcher.Watched.Last().ShouldBe(new[] { @"C:\w", @"C:\v", @"C:\u" }, ignoreOrder: true);
    }

    // ---- Watch.Scan

    [Test]
    public async Task Scan_InsideRetention_RegisteredWithItsTimestamp()
    {
        _files.AddFile(@"C:\w\new.md", Now.AddDays(-1));
        _files.AddFile(@"C:\w\old.md", Now.AddDays(-31));

        await StartAsync();

        var registration = _batches.Single().Single();
        registration.FilePath.ShouldBe(@"C:\w\new.md");
        registration.GeneratedAtUtc.ShouldBe(Now.AddDays(-1).UtcDateTime);
        _registeredEvents.ShouldBe(1);
    }

    [Test]
    public async Task Scan_RetentionZero_OldFileRegistered()
    {
        _files.AddFile(@"C:\w\old.md", Now.AddDays(-400));

        await StartAsync(retentionDays: 0);

        Registered.ShouldBe(new[] { @"C:\w\old.md" });
    }

    [Test]
    public async Task Scan_ListedWithSameOrNewerTime_Skipped()
    {
        _files.AddFile(@"C:\w\same.md", Now.AddDays(-1));
        _files.AddFile(@"C:\w\newer.md", Now.AddDays(-1));
        _listed.Add(Listed(@"C:\w\same.md", Now.AddDays(-1)));
        _listed.Add(Listed(@"C:\w\newer.md", Now));

        await StartAsync();

        _batches.ShouldBeEmpty();
        _registeredEvents.ShouldBe(0);
    }

    [Test]
    public async Task Scan_MoreThanMaxCount_NewestInOneBatch()
    {
        for (var i = 1; i <= 4; i++)
        {
            _files.AddFile($@"C:\w\{i}.md", Now.AddHours(-i));
        }

        await StartAsync(maxCount: 2);

        _batches.Single().Select(r => r.FilePath).ShouldBe(new[] { @"C:\w\1.md", @"C:\w\2.md" });
    }

    [Test]
    public async Task Scan_ListFull_OlderThanOldestEntrySkipped()
    {
        _listed.Add(Listed(@"C:\x\1.md", Now.AddDays(-2)));
        _listed.Add(Listed(@"C:\x\2.md", Now.AddDays(-1)));
        _files.AddFile(@"C:\w\older.md", Now.AddDays(-3));
        _files.AddFile(@"C:\w\newer.md", Now);

        await StartAsync(maxCount: 2);

        Registered.ShouldBe(new[] { @"C:\w\newer.md" });
    }

    [Test]
    public async Task Scan_ExcludedFolders_NotEntered()
    {
        _profiles["A"].ExcludedFolders.Add("bin");
        _files.AddFile(@"C:\w\bin\a.md", Now);
        _files.AddFile(@"C:\w\.git\b.md", Now);
        _files.AddFile(@"C:\w\doc\c.md", Now);

        await StartAsync();

        Registered.ShouldBe(new[] { @"C:\w\doc\c.md" });
    }

    [Test]
    public async Task Scan_FolderThrows_NextFolderScanned()
    {
        _profiles["A"].WatchedFolders.Add(@"C:\v");
        _files.ThrowingFolders.Add(@"C:\w");
        _files.AddFile(@"C:\v\a.md", Now);

        await StartAsync();

        Registered.ShouldBe(new[] { @"C:\v\a.md" });
    }

    [Test]
    public async Task Scan_NewFolderAdded_OnlyThatFolderScanned()
    {
        _files.Folders.Add(@"C:\v");
        var service = await StartAsync();
        _files.EnumeratedFolders.Clear();

        await AddWatchedAsync(@"C:\v");
        await service.WhenIdleAsync();

        _files.EnumeratedFolders.ShouldBe(new[] { @"C:\v" });
    }

    [Test]
    public async Task Scan_FolderRemovedMidScan_NothingRegistered()
    {
        _files.AddFile(@"C:\w\a.md", Now);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _files.OnEnumerate = _ =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
        };
        var service = Create();
        service.Start();
        entered.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();

        await RemoveWatchedAsync(@"C:\w");
        release.Set();
        await service.WhenIdleAsync();

        _batches.ShouldBeEmpty();
        _registeredEvents.ShouldBe(0);
    }

    [Test]
    public async Task Scan_Dispose_CancelsTheScan()
    {
        _files.AddFile(@"C:\w\a.md", Now);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _files.OnEnumerate = _ =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
        };
        var service = Create();
        service.Start();
        entered.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();

        service.Dispose();
        release.Set();
        await service.WhenIdleAsync();

        _batches.ShouldBeEmpty();
        _watcher.Disposed.ShouldBeTrue();
    }

    // ---- Watch.Register

    [Test]
    public async Task Register_NewFile_RootTypeSizeAndTime()
    {
        var service = await StartAsync();
        _files.AddFile(@"C:\w\sub\x_plan.md", Now, length: 42);

        await ChangeAsync(service, @"C:\w\sub\x_plan.md");

        var registration = _batches.Single().Single();
        registration.SourceFolders.ShouldBe(new[] { @"C:\w" });
        registration.FileType.ShouldBe(RecentFileType.Plan);
        registration.FileSizeBytes.ShouldBe(42);
        registration.GeneratedAtUtc.ShouldBe(Now.UtcDateTime);
        _registeredEvents.ShouldBe(1);
    }

    [Test]
    public async Task Register_ListedExport_TypeKeptAndSourcesUnited()
    {
        var service = await StartAsync();
        _listed.Add(Listed(@"C:\w\r.xml", Now.AddHours(-1), RecentFileType.Repomix_Xml, @"C:\src"));
        _files.AddFile(@"C:\w\r.xml", Now);

        await ChangeAsync(service, @"C:\w\r.xml");

        var registration = _batches.Single().Single();
        registration.FileType.ShouldBe(RecentFileType.Repomix_Xml);
        registration.SourceFolders.ShouldBe(new[] { @"C:\src", @"C:\w" });
    }

    [TestCase(@"C:\w\a.txt", true)]
    [TestCase(@"C:\w\bin\a.md", true)]
    [TestCase(@"C:\w\missing.md", false)]
    public async Task Register_NotMatchingExcludedOrMissing_Ignored(string path, bool exists)
    {
        _profiles["A"].ExcludedFolders.Add("bin");
        var service = await StartAsync();
        if (exists)
        {
            _files.AddFile(path, Now);
        }

        await ChangeAsync(service, path);

        _batches.ShouldBeEmpty();
        _registeredEvents.ShouldBe(0);
    }

    [Test]
    public async Task Register_OneFileThrows_OthersRegistered()
    {
        var service = await StartAsync();
        _files.AddFile(@"C:\w\a.md", Now);
        _files.ThrowingFiles.Add(@"C:\w\bad.md");

        await ChangeAsync(service, @"C:\w\bad.md", @"C:\w\a.md");

        Registered.ShouldBe(new[] { @"C:\w\a.md" });
    }

    [Test]
    public async Task Register_NestedWatchedFolders_LongestRoot()
    {
        _profiles["A"].WatchedFolders.Add(@"C:\w\inner");
        _files.Folders.Add(@"C:\w\inner");
        var service = await StartAsync();
        _files.AddFile(@"C:\w\inner\a.md", Now);

        await ChangeAsync(service, @"C:\w\inner\a.md");

        _batches.Single().Single().SourceFolders.ShouldBe(new[] { @"C:\w\inner" });
    }

    // ---- Watch.Time: the file system reports max(creation, last write); the service takes it as is.

    [Test]
    public void Time_OldLastWriteFreshCreation_CreationTimeReported()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddYears(-3));
            var files = new WatchedFileSystem(NullLogger<WatchedFileSystem>.Instance);

            files.GetTimestamp(path).UtcDateTime.ShouldBe(File.GetCreationTimeUtc(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
