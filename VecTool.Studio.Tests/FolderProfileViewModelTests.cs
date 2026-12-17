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
        new(_store, TestExclusions.Real(), _last, _dialogs, NullLogger<FolderProfileViewModel>.Instance);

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

    // ---- Profile.ProfilesChanged

    [Test]
    public async Task ProfilesChanged_CreateRemoveAndAddFolder_Raised()
    {
        _dialogs.ConfirmAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;

        vm.NewProfileName = "New";
        await vm.CreateProfileCommand.ExecuteAsync(null);
        await vm.AddFolderCommand.ExecuteAsync(null);
        await vm.RemoveProfileCommand.ExecuteAsync(null);

        raised.ShouldBe(3);
        vm.AllProfiles.Keys.ShouldBe(new[] { "A", "B" }, ignoreOrder: true);
    }

    [Test]
    public async Task ProfilesChanged_SaveThrows_NotRaised()
    {
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\r");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;

        await vm.AddFolderCommand.ExecuteAsync(null);

        raised.ShouldBe(0);
    }

    // ---- Profile.EditFolder

    private void UseThreeFolders() =>
        _profiles["A"].FolderPaths = new List<string> { @"C:\a", @"C:\b", @"C:\c" };

    [Test]
    public async Task EditFolder_Picked_ReplacedAtSamePositionAndSaved()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\d");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a", @"C:\d", @"C:\c" });
        _profiles["A"].FolderPaths.ShouldBe(new[] { @"C:\a", @"C:\d", @"C:\c" });
        vm.SelectedFolder.ShouldBe(@"C:\d");
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
        raised.ShouldBe(1);
    }

    [Test]
    public async Task EditFolder_PickerStartsAtOldFolder()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\d");
        var vm = Create();
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        await _dialogs.Received(1).PickFolderAsync(Arg.Any<string>(), @"C:\b");
    }

    [Test]
    public async Task EditFolder_Cancelled_NothingSaved()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditFolder_SameFolder_NothingSaved()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\b");
        var vm = Create();
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditFolder_DuplicateOfOtherEntry_NothingSaved()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\c");
        var vm = Create();
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditFolder_SaveThrows_OldRestoredAndError()
    {
        UseThreeFolders();
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\d");
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedFolder = @"C:\b";

        await vm.EditFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        _profiles["A"].FolderPaths.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        vm.SelectedFolder.ShouldBe(@"C:\b");
        raised.ShouldBe(0);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    [Test]
    public void EditFolder_NoSelection_CannotExecute()
    {
        Create().EditFolderCommand.CanExecute(null).ShouldBeFalse();
    }

    // ---- Profile.RemoveFolder

    [Test]
    public async Task RemoveFolder_Selected_RemovedSavedAndRaised()
    {
        UseThreeFolders();
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedFolder = @"C:\a";

        await vm.RemoveFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\b", @"C:\c" });
        _profiles["A"].FolderPaths.ShouldBe(new[] { @"C:\b", @"C:\c" });
        vm.SelectedFolder.ShouldBeNull();
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
        raised.ShouldBe(1);
    }

    [Test]
    public async Task RemoveFolder_SaveThrows_RestoredAndError()
    {
        UseThreeFolders();
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedFolder = @"C:\b";

        await vm.RemoveFolderCommand.ExecuteAsync(null);

        vm.SelectedFolders.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        _profiles["A"].FolderPaths.ShouldBe(new[] { @"C:\a", @"C:\b", @"C:\c" });
        vm.SelectedFolder.ShouldBe(@"C:\b");
        raised.ShouldBe(0);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    [Test]
    public void RemoveFolder_NoSelection_CannotExecute()
    {
        Create().RemoveFolderCommand.CanExecute(null).ShouldBeFalse();
    }

    // ---- Profile.AddWatchedFolder

    [Test]
    public async Task AddWatchedFolder_Picked_NormalizedSavedAndRaised()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\w\");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"C:\w" });
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
        raised.ShouldBe(1);
    }

    [Test]
    public async Task AddWatchedFolder_UnderAppData_StoredWithVariable()
    {
        var picked = Path.Combine(Environment.GetEnvironmentVariable("APPDATA")!, "VecTool", "w");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(picked);
        var vm = Create();

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
    }

    [Test]
    public async Task AddWatchedFolder_DuplicateOfVariableForm_NothingSaved()
    {
        _profiles["A"].WatchedFolders.Add(@"%APPDATA%\VecTool\w");
        var picked = Path.Combine(Environment.GetEnvironmentVariable("APPDATA")!, "VecTool", "w");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(picked);
        var vm = Create();

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddWatchedFolder_Cancelled_NothingSaved()
    {
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBeEmpty();
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [TestCase(@"c:\W")]
    [TestCase(@"C:\w\")]
    public async Task AddWatchedFolder_Duplicate_NothingSaved(string picked)
    {
        _profiles["A"].WatchedFolders.Add(@"C:\w");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(picked);
        var vm = Create();

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task AddWatchedFolder_NoProfile_Warns()
    {
        _profiles.Clear();
        var vm = Create();

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), "Please select or create a vector store first.", MessageType.Warning);
        await _dialogs.DidNotReceive().PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>());
    }

    [Test]
    public async Task AddWatchedFolder_SaveThrows_RolledBackAndError()
    {
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\w");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;

        await vm.AddWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBeEmpty();
        _profiles["A"].WatchedFolders.ShouldBeEmpty();
        raised.ShouldBe(0);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    // ---- Profile.RemoveWatchedFolder

    [Test]
    public async Task RemoveWatchedFolder_Selected_RemovedSavedAndRaised()
    {
        _profiles["A"].WatchedFolders.AddRange(new[] { @"C:\w1", @"C:\w2" });
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.RemoveWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w2" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"C:\w2" });
        raised.ShouldBe(1);
    }

    [Test]
    public async Task RemoveWatchedFolder_SaveThrows_RestoredAndError()
    {
        _profiles["A"].WatchedFolders.AddRange(new[] { @"C:\w1", @"C:\w2" });
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        var vm = Create();
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.RemoveWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    [Test]
    public void RemoveWatchedFolder_NoSelection_Disabled()
    {
        Create().RemoveWatchedFolderCommand.CanExecute(null).ShouldBeFalse();
    }

    // ---- Profile.EditWatchedFolder

    private static string AppData(params string[] parts) =>
        Path.Combine(new[] { Environment.GetEnvironmentVariable("APPDATA")! }.Concat(parts).ToArray());

    private void UseWatched(params string[] folders) => _profiles["A"].WatchedFolders.AddRange(folders);

    [Test]
    public async Task EditWatchedFolder_Picked_NormalizedReplacedAndSaved()
    {
        UseWatched(@"C:\w1", @"C:\w2", @"C:\w3");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\n\");
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedWatchedFolder = @"C:\w2";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\n", @"C:\w3" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\n", @"C:\w3" });
        vm.SelectedWatchedFolder.ShouldBe(@"C:\n");
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
        raised.ShouldBe(1);
    }

    [Test]
    public async Task EditWatchedFolder_UnderAppData_StoredWithVariable()
    {
        UseWatched(@"C:\w1");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(AppData("VecTool", "w"));
        var vm = Create();
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
    }

    [Test]
    public async Task EditWatchedFolder_StartsAtExpandedOldFolder()
    {
        UseWatched(@"%APPDATA%\VecTool\x");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();
        vm.SelectedWatchedFolder = @"%APPDATA%\VecTool\x";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        await _dialogs.Received(1).PickFolderAsync(Arg.Any<string>(), AppData("VecTool", "x"));
    }

    [Test]
    public async Task EditWatchedFolder_DuplicateOfOtherEntryDifferentCase_NothingSaved()
    {
        UseWatched(@"C:\w1", @"C:\w2");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"c:\W2");
        var vm = Create();
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditWatchedFolder_SameFolderViaVariableForm_NothingSaved()
    {
        UseWatched(@"%APPDATA%\VecTool\w");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(AppData("VecTool", "w"));
        var vm = Create();
        vm.SelectedWatchedFolder = @"%APPDATA%\VecTool\w";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"%APPDATA%\VecTool\w" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditWatchedFolder_Cancelled_NothingSaved()
    {
        UseWatched(@"C:\w1");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns((string?)null);
        var vm = Create();
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w1" });
        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task EditWatchedFolder_SaveThrows_OldRestoredAndError()
    {
        UseWatched(@"C:\w1", @"C:\w2");
        _dialogs.PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>()).Returns(@"C:\n");
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Do(_ => throw new IOException("disk"));
        var vm = Create();
        var raised = 0;
        vm.ProfilesChanged += (_, _) => raised++;
        vm.SelectedWatchedFolder = @"C:\w1";

        await vm.EditWatchedFolderCommand.ExecuteAsync(null);

        vm.WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        _profiles["A"].WatchedFolders.ShouldBe(new[] { @"C:\w1", @"C:\w2" });
        vm.SelectedWatchedFolder.ShouldBe(@"C:\w1");
        raised.ShouldBe(0);
        await _dialogs.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Is<string>(m => m.Contains("disk")), MessageType.Error);
    }

    // ---- Profile.SwitchProfile

    [Test]
    public void SwitchProfile_ShowsItsWatchedFoldersAndClearsSelection()
    {
        _profiles["A"].WatchedFolders.Add(@"C:\wa");
        _profiles["B"].WatchedFolders.Add(@"C:\wb");
        var vm = Create();
        vm.SelectedWatchedFolder = @"C:\wa";

        vm.SelectedProfile = "B";

        vm.WatchedFolders.ShouldBe(new[] { @"C:\wb" });
        vm.SelectedWatchedFolder.ShouldBeNull();
    }

    [Test]
    public void SelectedProfileChanged_ClearsSelectedFolder()
    {
        var vm = Create();
        vm.SelectedFolder = @"C:\a";

        vm.SelectedProfile = "B";

        vm.SelectedFolder.ShouldBeNull();
    }

    [Test]
    public void SwitchProfile_NoProfile_EmptyList()
    {
        _profiles["A"].WatchedFolders.Add(@"C:\wa");
        var vm = Create();

        vm.SelectedProfile = null;

        vm.WatchedFolders.ShouldBeEmpty();
    }

    [Test]
    public async Task UpdateExclusions_SavesAndShowsInEffectiveConfig()
    {
        var vm = Create();

        var ok = await vm.UpdateExclusionsAsync("A", ["dotnet"], ["*.log"], ["old-docs"]);

        ok.ShouldBeTrue();
        _profiles["A"].Presets.ShouldBe(["dotnet"]);
        _store.Received(1).SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
        vm.SelectedProfile = "A";
        vm.EffectiveConfig.ExcludedFolders.ShouldContain("old-docs");
        vm.EffectiveConfig.ExcludedFiles.ShouldContain("*.log");
    }

    [Test]
    public async Task UpdateExclusions_SaveFails_RollsBack()
    {
        _profiles["A"].ExcludedFolders = ["keep"];
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk"));
        var vm = Create();

        var ok = await vm.UpdateExclusionsAsync("A", ["dotnet"], [], ["other"]);

        ok.ShouldBeFalse();
        _profiles["A"].ExcludedFolders.ShouldBe(["keep"]);
        _profiles["A"].Presets.ShouldBeEmpty();
    }

    [Test]
    public async Task UpdateExclusions_IncludedFiles_SavedWhenGivenAndKeptWhenNull()
    {
        var vm = Create();

        await vm.UpdateExclusionsAsync("A", [], [], [], ["*.cs"]);
        _profiles["A"].IncludedFiles.ShouldBe(["*.cs"]);

        await vm.UpdateExclusionsAsync("A", [], [], []);
        _profiles["A"].IncludedFiles.ShouldBe(["*.cs"]);
    }

    [Test]
    public async Task UpdateExclusions_SaveFails_RollsBackIncludedFiles()
    {
        _profiles["A"].IncludedFiles = ["*.md"];
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk"));
        var vm = Create();

        (await vm.UpdateExclusionsAsync("A", [], [], [], ["*.cs"])).ShouldBeFalse();

        _profiles["A"].IncludedFiles.ShouldBe(["*.md"]);
    }

    [Test]
    public async Task UpdateTestSolution_SavesAndKeepsValueAfterReload()
    {
        var vm = Create();

        (await vm.UpdateTestSolutionAsync("A", @"C:\r\a.slnx")).ShouldBeTrue();

        _store.Received(1).SaveAll(Arg.Is<Dictionary<string, VectorStoreConfig>>(d => d["A"].TestSolution == @"C:\r\a.slnx"));
        vm.SelectedProfile = "A";
        vm.EffectiveConfig.TestSolution.ShouldBe(@"C:\r\a.slnx");
    }

    [Test]
    public async Task UpdateTestSolution_Null_ClearsTheValue()
    {
        _profiles["A"].TestSolution = @"C:\r\a.slnx";
        var vm = Create();

        (await vm.UpdateTestSolutionAsync("A", null)).ShouldBeTrue();

        _profiles["A"].TestSolution.ShouldBeNull();
    }

    [Test]
    public async Task UpdateTestSolution_RemovedProfile_ReturnsFalseAndSavesNothing()
    {
        var vm = Create();

        (await vm.UpdateTestSolutionAsync("Gone", @"C:\r\a.sln")).ShouldBeFalse();

        _store.DidNotReceive().SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>());
    }

    [Test]
    public async Task UpdateTestSolution_SaveFails_RollsBack()
    {
        _profiles["A"].TestSolution = @"C:\r\old.sln";
        _store.When(s => s.SaveAll(Arg.Any<Dictionary<string, VectorStoreConfig>>())).Throw(new IOException("disk"));
        var vm = Create();

        (await vm.UpdateTestSolutionAsync("A", @"C:\r\new.sln")).ShouldBeFalse();

        _profiles["A"].TestSolution.ShouldBe(@"C:\r\old.sln");
    }
}
