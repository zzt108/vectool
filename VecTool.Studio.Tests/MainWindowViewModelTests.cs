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
public class MainWindowViewModelTests
{
    private IDialogService _dialogs = null!;
    private IHandlerFactory _factory = null!;
    private IMarkdownExporter _exporter = null!;
    private IOutputPathSuggester _paths = null!;
    private IAppShell _shell = null!;
    private IProfileStore _store = null!;
    private ShellState _state = null!;
    private VectorStoreConfig _config = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogs = Substitute.For<IDialogService>();
        _factory = Substitute.For<IHandlerFactory>();
        _exporter = Substitute.For<IMarkdownExporter>();
        _factory.CreateMarkdownExporter().Returns(_exporter);
        _paths = Substitute.For<IOutputPathSuggester>();
        _paths.SuggestAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>(), Arg.Any<RecentFileType>()).Returns(@"C:\out\p_main.md");
        _shell = Substitute.For<IAppShell>();
        _shell.VersionText.Returns("1.2.3");
        _store = Substitute.For<IProfileStore>();
        _config = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\r" } };
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig> { ["p"] = _config });
        _store.CreateDefault().Returns(_ => new VectorStoreConfig());
        _state = new ShellState();
    }

    private MainWindowViewModel Create(bool withFolders = true)
    {
        if (!withFolders)
        {
            _config.FolderPaths = new List<string>();
        }
        var folders = new FolderProfileViewModel(_store, Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        return new MainWindowViewModel(folders, _state, _dialogs, _factory, _paths, _shell, NullLogger<MainWindowViewModel>.Instance);
    }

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
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns((string?)null);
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

        await _exporter.Received(1).ExportAsync(@"C:\out\x.md", _config);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains(@"C:\out\x.md")), MessageType.Information);
    }

    [Test]
    public async Task ConvertToMd_PathChosen_IsBusyDuringExportAndNotAfter()
    {
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns(@"C:\out\x.md");
        var busyDuringExport = false;
        _exporter.ExportAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>())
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
    public void WindowTitle_NoProfile_ShowsVersionOnly()
    {
        _store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig>());
        var vm = Create();

        vm.WindowTitle.ShouldBe("VecTool v1.2.3");
    }

    [Test]
    public async Task ConvertToMd_ExporterThrows_ErrorShownAndNotBusy()
    {
        _dialogs.PickSaveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<FileFilter>>()).Returns(@"C:\out\x.md");
        _exporter.ExportAsync(Arg.Any<string>(), Arg.Any<VectorStoreConfig>()).ThrowsAsync(new IOException("boom"));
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

    [Test]
    public void WindowTitle_ShowsVersionAndProfile()
    {
        var vm = Create();

        vm.WindowTitle.ShouldBe("VecTool v1.2.3 - p");
    }
}
