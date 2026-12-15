using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Handlers;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests;

[TestFixture]
public class FolderProfileViewModelTests
{
    private IProfileStore _store = null!;
    private ILastSelectionService _last = null!;
    private IDialogService _dialogs = null!;
    private Dictionary<string, VectorStoreConfig> _profiles = null!;

    [SetUp]
    public void SetUp()
    {
        _store = Substitute.For<IProfileStore>();
        _last = Substitute.For<ILastSelectionService>();
        _dialogs = Substitute.For<IDialogService>();
        _profiles = new Dictionary<string, VectorStoreConfig>
        {
            ["A"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\a" } },
            ["B"] = new VectorStoreConfig { FolderPaths = new List<string> { @"C:\b1", @"C:\b2" } },
        };
        _store.LoadAll().Returns(_ => _profiles);
        _store.CreateDefault().Returns(_ => new VectorStoreConfig());
    }

    private FolderProfileViewModel Create() =>
        new(_store, _last, _dialogs, NullLogger<FolderProfileViewModel>.Instance);

    // ---- Profile.LoadRestoresLast

    [Test]
    public void LoadRestoresLast_LastExists_SelectsItAndShowsFolders()
    {
        _last.GetLastSelectedVectorStore().Returns("B");

        var vm = Create();

        vm.SelectedProfile.ShouldBe("B");
        vm.SelectedFolders.ShouldBe(new[] { @"C:\b1", @"C:\b2" });
        _last.DidNotReceive().SetLastSelectedVectorStore(Arg.Any<string?>());
    }

    [Test]
    public void LoadRestoresLast_LastMissing_SelectsFirstWithoutWriting()
    {
        _last.GetLastSelectedVectorStore().Returns("X");

        var vm = Create();

        vm.SelectedProfile.ShouldBe("A");
        _last.DidNotReceive().SetLastSelectedVectorStore(Arg.Any<string?>());
    }

    [Test]
    public void LoadRestoresLast_NoProfiles_NoneSelectedWithoutWriting()
    {
        _profiles.Clear();

        var vm = Create();

        vm.SelectedProfile.ShouldBeNull();
        vm.SelectedFolders.ShouldBeEmpty();
        _last.DidNotReceive().SetLastSelectedVectorStore(Arg.Any<string?>());
    }

    [Test]
    public void LoadRestoresLast_FolderPathsNull_EmptyFolderList()
    {
        _profiles["B"].FolderPaths = null;
        _last.GetLastSelectedVectorStore().Returns("B");

        var vm = Create();

        vm.SelectedFolders.ShouldBeEmpty();
    }

    // ---- Profile.SelectRemembers

    [Test]
    public void SelectRemembers_UserSelectsProfile_StoresLastSelection()
    {
        _last.GetLastSelectedVectorStore().Returns("B");
        var vm = Create();

        vm.SelectedProfile = "A";

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a" });
        _last.Received(1).SetLastSelectedVectorStore("A");
    }

    // ---- Profile.CreateValidates

    [Test]
    public async Task CreateValidates_Whitespace_WarnsAndDoesNotSave()
    {
        var vm = Create();
        vm.NewProfileName = "  ";

        await vm.CreateProfileCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "Please enter a name for the new vector store.", MessageType.Warning);
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task CreateValidates_Duplicate_Warns()
    {
        var vm = Create();
        vm.NewProfileName = "A";

        await vm.CreateProfileCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "A vector store named 'A' already exists.", MessageType.Warning);
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task CreateValidates_DifferentCase_IsCreated()
    {
        var vm = Create();
        vm.NewProfileName = "a";

        await vm.CreateProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldContain("a");
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task CreateValidates_TrimmedName_SavedSelectedClearedAndInfo()
    {
        var vm = Create();
        vm.NewProfileName = " New ";

        await vm.CreateProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldContain("New");
        vm.SelectedProfile.ShouldBe("New");
        vm.NewProfileName.ShouldBe(string.Empty);
        _store.Received(1).SaveAll(Arg.Is<Dictionary<string, VectorStoreConfig>>(d => d.ContainsKey("New")));
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "Vector store 'New' created.", MessageType.Information);
    }

    [Test]
    public async Task CreateValidates_SaveThrows_ErrorAndNotInList()
    {
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk"));
        var vm = Create();
        vm.NewProfileName = "New";

        await vm.CreateProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldNotContain("New");
        _profiles.ContainsKey("New").ShouldBeFalse();
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    // ---- Profile.Remove

    [Test]
    public async Task Remove_Confirmed_RemovedSavedAndNextSelected()
    {
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        var vm = Create();
        vm.SelectedProfile = "A";

        await vm.RemoveProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldBe(new[] { "B" });
        vm.SelectedProfile.ShouldBe("B");
        vm.SelectedFolders.ShouldBe(new[] { @"C:\b1", @"C:\b2" });
        _store.Received(1).SaveAll(Arg.Is<Dictionary<string, VectorStoreConfig>>(d => !d.ContainsKey("A") && d.ContainsKey("B")));
    }

    [Test]
    public async Task Remove_Declined_NothingChanges()
    {
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(false);
        var vm = Create();
        vm.SelectedProfile = "A";

        await vm.RemoveProfileCommand.ExecuteAsync(null);

        vm.Profiles.Count.ShouldBe(2);
        vm.SelectedProfile.ShouldBe("A");
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task Remove_LastProfile_NoneSelectedAndCommandDisabled()
    {
        _profiles.Remove("B");
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        var vm = Create();

        await vm.RemoveProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldBeEmpty();
        vm.SelectedProfile.ShouldBeNull();
        vm.SelectedFolders.ShouldBeEmpty();
        vm.RemoveProfileCommand.CanExecute(null).ShouldBeFalse();
    }

    [Test]
    public async Task Remove_SaveThrows_ErrorAndProfileKept()
    {
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _store.When(x => x.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        var vm = Create();
        vm.SelectedProfile = "A";

        await vm.RemoveProfileCommand.ExecuteAsync(null);

        vm.Profiles.ShouldContain("A");
        vm.SelectedProfile.ShouldBe("A");
        _profiles.ShouldContainKey("A");
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    [Test]
    public void Remove_NoProfileSelected_CommandDisabled()
    {
        _profiles.Clear();

        Create().RemoveProfileCommand.CanExecute(null).ShouldBeFalse();
    }

    // ---- Profile.AddFolder

    [Test]
    public async Task AddFolder_NoProfileSelected_WarnsAndSavesNothing()
    {
        _profiles.Clear();
        var vm = Create();

        await vm.AddFolderCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "Please select or create a vector store first.", MessageType.Warning);
        await _dialogs.DidNotReceive().PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>());
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddFolder_PickerCancelled_NothingSaved()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();

        await vm.AddFolderCommand.ExecuteAsync(null);

        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddFolder_NewFolder_AddedAndSaved()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r");
        var vm = Create();

        await vm.AddFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldContain(@"C:\r");
        vm.HasFolders.ShouldBeTrue();
        vm.CurrentConfig.FolderPaths!.ShouldContain(@"C:\r");
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddFolder_Duplicate_NotAddedNotSaved()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r");
        var vm = Create();
        await vm.AddFolderCommand.ExecuteAsync(null);
        _store.ClearReceivedCalls();

        await vm.AddFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.Count(f => f == @"C:\r").ShouldBe(1);
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddFolder_SaveThrows_ErrorAndFolderRemoved()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r");
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk"));
        var vm = Create();

        await vm.AddFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldNotContain(@"C:\r");
        vm.CurrentConfig.FolderPaths!.ShouldNotContain(@"C:\r");
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }
}
