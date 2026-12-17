# Spec — Selected folders edit/remove

Issue: [001 issue.md](001%20issue.md). Phase 1 agreed 2026-12-17.

## 1. Context & Goal

On the main window's Folders tab the user cannot remove a folder from the **Selected folders** list (`VectorStoreConfig.FolderPaths`), and cannot change a folder in place in either list (**Selected folders**, **Watched folders**). Watched folders can already be removed (S4).

Goal:
- **Remove** for Selected folders: single selection, no confirm dialog. Same behaviour as the existing "Remove Watched Folder".
- **Edit** for both lists: the user selects a row and presses an edit button. The folder picker opens at the current folder, and the picked folder replaces the old one at the same position (the list order is the export order).
- Every change is saved at once through `TrySaveAsync` (rollback + error dialog on failure, `ProfilesChanged` on success), like the existing commands.

Decisions (user, 2026-12-17): edit = re-pick with the folder picker; remove = single row, no confirm; no Example Mapping.

Out of scope: multi-select, inline text editing, double-click to edit, unifying the duplicate rules of the two lists (see §4), the backlog item about the Avalonia app icon.

## 2. Affected Files

Modify:
- `VecTool.Studio.ViewModels/FolderProfileViewModel.cs` — `SelectedFolder` property; `EditFolderCommand`, `RemoveFolderCommand`, `EditWatchedFolderCommand`.
- `VecTool.Studio/MainWindow.axaml` — bind `SelectedItem` of the Selected folders `ListBox`; add the buttons "Edit Folder...", "Remove Folder", "Edit Watched Folder...".
- `VecTool.Studio.Tests/FolderProfileViewModelTests.cs` — new tests (§5).
- `.doc/USER_GUIDE.md` — Folders tab: edit and remove.
- `ChangeLog.md` — entry.
- `.doc/plans-issues.md` — remove the backlog line "main form: actual: cannot edit/remove Selected folders and watched folders."

No change to `IDialogService` (`PickFolderAsync(title, startFolder)` already takes a start folder), `VectorStoreConfig` or the profile store.

## 3. Architecture & Data Flow

All logic stays in `FolderProfileViewModel` (UI-agnostic, tested with NSubstitute fakes). The view only binds.

New members:

```csharp
[ObservableProperty]
[NotifyCanExecuteChangedFor(nameof(EditFolderCommand), nameof(RemoveFolderCommand))]
private string? _selectedFolder;

[RelayCommand(CanExecute = nameof(HasSelectedFolder))]        private async Task EditFolderAsync();
[RelayCommand(CanExecute = nameof(HasSelectedFolder))]        private async Task RemoveFolderAsync();
[RelayCommand(CanExecute = nameof(HasSelectedWatchedFolder))] private async Task EditWatchedFolderAsync();
```

`SelectedWatchedFolder` gets `EditWatchedFolderCommand` added to its `NotifyCanExecuteChangedFor`. `ApplySelection` (profile switch) also clears `SelectedFolder`.

**RemoveFolder** (mirror of `RemoveWatchedFolderAsync`): find the index in `config.FolderPaths`, remove from the config and from `SelectedFolders`, clear `SelectedFolder`, save. Rollback inserts it back at the same index and selects it again.

**EditFolder:**
1. Guard: a selected folder, a selected profile, and the folder is in `config.FolderPaths` (index ≥ 0); otherwise return.
2. `picked = await PickFolderAsync("Select a folder to replace '<old>'", old)`.
3. `null` (cancelled) → return. `picked == old` (ordinal) → return. `picked` already in `SelectedFolders` (ordinal, the rule `AddFolder` uses) → return. Nothing is saved, no message.
4. Replace at the index in `config.FolderPaths` and in `SelectedFolders`; `SelectedFolder = picked`.
5. `TrySaveAsync`; rollback puts `old` back at the index in both lists and selects it again.

**EditWatchedFolder:** the same steps with the watched-folder rules of `AddWatchedFolderAsync`:
- Start folder: `PathUtil.TryNormalize(old)` (expands `%APPDATA%`).
- `picked = PathUtil.TryNormalize(result)`; `null` → return.
- Duplicate check: case-insensitive against the normalized form of every **other** entry. Picking the same folder (also via the variable form) → no change.
- Stored value: `PathUtil.ContractKnownFolders(picked)`.

The replace-and-save part is the same for the three lists of commands; one private helper `ReplaceAtAsync(List<string> configList, ObservableCollection<string> shown, int index, string newValue, Action<string?> select, string failure)` (name may change in Phase 3) keeps it in one place. No new class (YAGNI).

SOLID: the ViewModel keeps one job (folder list editing of the selected profile). The dialog and store stay behind their seams (`IDialogService`, `IProfileStore`), so the commands are testable without a UI.

View (`MainWindow.axaml`):
- Selected folders header row: `Select Folders...` · `Edit Folder...` · `Remove Folder`.
- Selected folders `ListBox`: `SelectedItem="{Binding SelectedFolder}"`.
- Watched folders header row: `Add Watched Folder...` · `Edit Watched Folder...` · `Remove Watched Folder`.

## 4. Edge Cases & Risks

- **No selection / profile switch:** commands disabled (`CanExecute`); `ApplySelection` clears both selections so a command never acts on a row of another profile.
- **Selection not in the config** (config and view out of step): index < 0 → no-op, as in `RemoveWatchedFolderAsync`.
- **Picker cancelled, same folder, duplicate:** no change, nothing saved, `ProfilesChanged` not raised.
- **Save fails** (file locked, disk full): rollback restores value, position and selection; error dialog; `ProfilesChanged` not raised.
- **Old folder no longer exists on disk:** `AvaloniaDialogService` passes it to `TryGetFolderFromPathAsync`; for a missing folder the picker opens without a start location (expected; confirmed in the manual check). Edit is exactly the fix for this case.
- **Different duplicate rules:** Selected folders compare ordinal on the raw path (`C:\a` and `c:\A\` both allowed); Watched folders normalize and ignore case. Edit keeps each list's existing rule. Unifying them touches data already on disk: separate backlog item, not this feature.
- **Watched folder edit and the running watcher:** `ProfilesChanged` already makes `WatchedFolderService` re-read the profile (same path as add/remove), so the old folder is unwatched and the new one watched. No new code; covered by an existing event test and the manual check.
- **Concurrency:** all commands run on the UI thread; `RelayCommand` async commands are not re-entrant while running (default `AllowConcurrentExecutions = false`).
- **Memory:** no new subscriptions or events.

## 5. Verification Strategy — Rules & Examples

Example Mapping: not used (user decision 2026-12-17). Plain NUnit 4 + Shouldly + NSubstitute tests in `VecTool.Studio.Tests/FolderProfileViewModelTests.cs`, named like the existing ones:

Remove (Selected folders):
- `RemoveFolder_Selected_RemovedSavedAndRaised` — folder gone from `SelectedFolders` and `FolderPaths`, `SaveAll` called once, `ProfilesChanged` raised, `SelectedFolder` null.
- `RemoveFolder_SaveThrows_RestoredAndError` — back at the same index, selected again, error dialog, event not raised.
- `RemoveFolder_NoSelection_CannotExecute`.

Edit (Selected folders):
- `EditFolder_Picked_ReplacedAtSamePositionAndSaved` — middle of three folders replaced, order kept, new one selected, saved, event raised.
- `EditFolder_PickerStartsAtOldFolder` — `PickFolderAsync(Arg.Any<string>(), old)` received.
- `EditFolder_Cancelled_NothingSaved`.
- `EditFolder_SameFolder_NothingSaved`.
- `EditFolder_DuplicateOfOtherEntry_NothingSaved`.
- `EditFolder_SaveThrows_OldRestoredAndError`.
- `EditFolder_NoSelection_CannotExecute`.

Edit (Watched folders):
- `EditWatchedFolder_Picked_NormalizedReplacedAndSaved`.
- `EditWatchedFolder_UnderAppData_StoredWithVariable` — picked folder under `%APPDATA%` stored contracted.
- `EditWatchedFolder_StartsAtExpandedOldFolder` — stored `%APPDATA%\x` → picker gets the expanded path.
- `EditWatchedFolder_DuplicateOfOtherEntryDifferentCase_NothingSaved`.
- `EditWatchedFolder_SameFolderViaVariableForm_NothingSaved`.
- `EditWatchedFolder_Cancelled_NothingSaved`.
- `EditWatchedFolder_SaveThrows_OldRestoredAndError`.

Profile switch:
- `SelectedProfileChanged_ClearsSelectedFolder`.

All existing tests stay green (`dotnet test VecTool.Studio.Tests`, `dotnet test VecTool.sln`).

**Guided manual check** (with the user, last task): proves the bindings, button enablement and the real folder picker, which the ViewModel tests cannot show.
- Test data: a new profile `manual-check-folders` (created in the app) with three generated folders under the Generated folder of the project's manual-check base (`a`, `b`, `c`) as Selected folders and one as a Watched folder. No existing profile is touched.
- Steps: select `b` → Edit Folder... opens at `b` → pick `d` → list shows `a, d, c`; Remove Folder on `a` → `d, c`; Edit Watched Folder... → pick another folder → list updated; delete folder `c` on disk, then Edit on it → picker opens (no crash); restart the app → the changes are still there.
- Expected: `vectorStoreFolders.json` in `%APPDATA%\VecTool\` shows the new `FolderPaths` / `WatchedFolders` of `manual-check-folders`; no ERROR in the Studio log.
- Clean up: remove the profile `manual-check-folders` in the app; delete the generated folders with the user's approval.

## 6. Diagrams

Edit flow (both lists; the watched-folder variant normalizes and contracts the path):

```plantuml
@startuml
start
:User selects a row;
:Edit button enabled (CanExecute);
:PickFolderAsync(title, old folder);
if (Cancelled?) then (yes)
  stop
endif
if (Same as old or duplicate of another entry?) then (yes)
  :No change, nothing saved;
  stop
endif
:Replace at same index in config and list;
:Select the new folder;
if (TrySaveAsync succeeds?) then (yes)
  :Raise ProfilesChanged;
else (no)
  :Rollback to old folder at same index;
  :Show error dialog;
endif
stop
@enduml
```

Components involved:

```plantuml
@startuml
[MainWindow.axaml\nFolders tab] --> [FolderProfileViewModel] : bindings\n(SelectedFolder, commands)
[FolderProfileViewModel] --> [IDialogService] : PickFolderAsync
[FolderProfileViewModel] --> [IProfileStore] : SaveAll
[FolderProfileViewModel] --> [WatchedFolderService] : ProfilesChanged
[IProfileStore] --> [vectorStoreFolders.json]
@enduml
```
