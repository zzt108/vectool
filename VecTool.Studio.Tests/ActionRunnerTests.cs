using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Handlers;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class ActionRunnerTests
{
    private IDialogService _dialogs = null!;
    private ShellState _state = null!;
    private VectorStoreConfig _config = null!;
    private FolderProfileViewModel _folders = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogs = Substitute.For<IDialogService>();
        _state = new ShellState();
        _config = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\r" } };
        var store = Substitute.For<IProfileStore>();
        store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig> { ["p"] = _config });
        store.CreateDefault().Returns(_ => new VectorStoreConfig());
        _store = store;
    }

    private IProfileStore _store = null!;

    // The ViewModel reads the selected profile's folders in its constructor: set the config first.
    private ActionRunner Create(bool withFolders = true)
    {
        if (!withFolders)
        {
            _config.FolderPaths = new List<string>();
        }
        _folders = new FolderProfileViewModel(_store, Substitute.For<ILastSelectionService>(), _dialogs, NullLogger<FolderProfileViewModel>.Instance);
        return new ActionRunner(_folders, _state, _dialogs, NullLogger<ActionRunner>.Instance);
    }

    [Test]
    public async Task ActionRunner_NoFolders_ShowsWarning_BodyNotRun_IsBusyStaysFalse()
    {
        var ran = false;

        await Create(withFolders: false).RunAsync("X", true, () => { ran = true; return Task.CompletedTask; });

        ran.ShouldBeFalse();
        _state.IsBusy.ShouldBeFalse();
        await _dialogs.Received(1).ShowMessageAsync("No Folders Selected", "Please select one or more folders first.", MessageType.Warning);
    }

    [Test]
    public async Task ActionRunner_Success_SetsBusyDuringBody_ResetsAfter()
    {
        var busyDuring = false;

        await Create().RunAsync("X", true, () => { busyDuring = _state.IsBusy; return Task.CompletedTask; });

        busyDuring.ShouldBeTrue();
        _state.IsBusy.ShouldBeFalse();
    }

    [Test]
    public async Task ActionRunner_BodyThrows_ShowsErrorWithPrefix_ResetsBusy()
    {
        await Create().RunAsync("X", true, () => throw new InvalidOperationException("boom"));

        _state.IsBusy.ShouldBeFalse();
        await _dialogs.Received(1).ShowMessageAsync("Error", "An error occurred: boom", MessageType.Error);
    }

    [Test]
    public async Task ActionRunner_CustomErrorTitleAndPrefix_AreUsed()
    {
        await Create().RunAsync("X", true, () => throw new InvalidOperationException("boom"), "Test Error", "Test execution failed: ");

        await _dialogs.Received(1).ShowMessageAsync("Test Error", "Test execution failed: boom", MessageType.Error);
    }

    [Test]
    public async Task ActionRunner_RequireFoldersFalse_RunsBodyWithoutFolders()
    {
        var ran = false;

        await Create(withFolders: false).RunAsync("X", false, () => { ran = true; return Task.CompletedTask; });

        ran.ShouldBeTrue();
        await _dialogs.DidNotReceive().ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<MessageType>());
    }
}
