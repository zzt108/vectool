using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.Tests.Fakes;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class MainWindowViewModelTests
{
    private IDialogService _dialogs = null!;
    private IAppShell _shell = null!;
    private IProfileStore _store = null!;
    private ShellState _state = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogs = Substitute.For<IDialogService>();
        _shell = Substitute.For<IAppShell>();
        _shell.VersionText.Returns("1.2.3");
        _store = Substitute.For<IProfileStore>();
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig>
        {
            ["p"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\r" } },
        });
        _store.CreateDefault().Returns(_ => new VectorStoreConfig());
        _state = new ShellState();
    }

    private MainWindowViewModel Create()
    {
        var folders = new FolderProfileViewModel(_store, TestExclusions.Real(), Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        var runner = new ActionRunner(folders, _state, _dialogs, NullLogger<ActionRunner>.Instance);
        var actions = new ActionsViewModel(runner, folders, _state, _dialogs, Substitute.For<IHandlerFactory>(), Substitute.For<IOutputPathSuggester>(), Substitute.For<ISolutionFinder>());
        var manager = Substitute.For<IRecentFilesManager>();
        manager.GetRecentFiles().Returns(new List<RecentFileInfo>());
        var files = new FakeWatchedFileSystem();
        var watched = new WatchedFolderService(new FakeFolderWatcher(), files, manager, new RecentFilesConfig(200, 30, "unused"),
            new WatchedFileFilter(null), TimeProvider.System, folders, NullLogger<WatchedFolderService>.Instance);
        var recent = new RecentFilesViewModel(manager, folders, files, Substitute.For<IFileShellService>(), _dialogs,
            new FakeUiDispatcher(), new FakeBackgroundRunner(), _state, watched, TimeProvider.System, NullLogger<RecentFilesViewModel>.Instance);
        var settings = new VecTool.Studio.ViewModels.Settings.ExclusionSettingsViewModel(folders, TestExclusions.Real(), Substitute.For<VecTool.Configuration.IPresetStore>(),
            _dialogs, Substitute.For<IVtIgnoreFiles>(), Substitute.For<IFileShellService>(), NullLogger<VecTool.Studio.ViewModels.Settings.ExclusionSettingsViewModel>.Instance);
        return new MainWindowViewModel(folders, _state, actions, recent, settings, _dialogs, _shell, NullLogger<MainWindowViewModel>.Instance);
    }

    [Test]
    public void WindowTitle_NoProfile_ShowsVersionOnly()
    {
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig>());
        var vm = Create();

        vm.WindowTitle.ShouldBe("VecTool v1.2.3");
    }

    [Test]
    public void WindowTitle_ShowsVersionAndProfile()
    {
        var vm = Create();

        vm.WindowTitle.ShouldBe("VecTool v1.2.3 - p");
    }
}
