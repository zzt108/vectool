# Todo — Selected folders edit/remove

Spec: [spec.md](spec.md). Phase 2 planned 2026-12-17. Branch `feature/selected-folders-edit-remove`.

Tests: plain NUnit 4 + Shouldly + NSubstitute in `VecTool.Studio.Tests/FolderProfileViewModelTests.cs` (no Example Mapping, user decision 2026-12-17).

## ViewModel

- [ ] **1. `SelectedFolder` property + profile-switch reset.** In `FolderProfileViewModel`: `[ObservableProperty] string? _selectedFolder`; `ApplySelection` clears `SelectedFolder` (and keeps clearing `SelectedWatchedFolder`). Test `SelectedProfileChanged_ClearsSelectedFolder`.
  - Verification: `dotnet test VecTool.Studio.Tests` green, new test passes.

- [ ] **2. Shared replace-and-save helper.** Private `ReplaceAtAsync(configList, shown, index, newValue, select, failure)`: replace at index in config and view, select the new value, `TrySaveAsync` with a rollback that puts the old value back at the same index and selects it again. No caller yet beyond what task 3 needs; no behaviour change.
  - Verification: build green, existing tests green.

- [ ] **3. `EditFolderCommand` (Selected folders).** `CanExecute = HasSelectedFolder`; `SelectedFolder` notifies it. Guard (selection, profile, index ≥ 0) → `PickFolderAsync("Select a folder to replace '<old>'", old)` → cancelled / same (ordinal) / duplicate (ordinal) → no-op → `ReplaceAtAsync`. Tests:
  - `EditFolder_Picked_ReplacedAtSamePositionAndSaved`
  - `EditFolder_PickerStartsAtOldFolder`
  - `EditFolder_Cancelled_NothingSaved`
  - `EditFolder_SameFolder_NothingSaved`
  - `EditFolder_DuplicateOfOtherEntry_NothingSaved`
  - `EditFolder_SaveThrows_OldRestoredAndError`
  - `EditFolder_NoSelection_CannotExecute`
  - Verification: the 7 tests pass, `dotnet test VecTool.Studio.Tests` green.

- [ ] **4. `RemoveFolderCommand` (Selected folders).** Mirror of `RemoveWatchedFolderAsync`: index lookup, remove from config + view, clear selection, save; rollback re-inserts at the same index and selects it. `SelectedFolder` notifies it. Tests:
  - `RemoveFolder_Selected_RemovedSavedAndRaised`
  - `RemoveFolder_SaveThrows_RestoredAndError`
  - `RemoveFolder_NoSelection_CannotExecute`
  - Verification: the 3 tests pass, suite green.

- [ ] **5. `EditWatchedFolderCommand`.** `CanExecute = HasSelectedWatchedFolder`; add it to `SelectedWatchedFolder`'s `NotifyCanExecuteChangedFor`. Start folder `PathUtil.TryNormalize(old)`; picked normalized; duplicate check case-insensitive against the normalized form of every other entry; same folder (also via `%APPDATA%` form) → no-op; store `PathUtil.ContractKnownFolders(picked)` via `ReplaceAtAsync`. Tests:
  - `EditWatchedFolder_Picked_NormalizedReplacedAndSaved`
  - `EditWatchedFolder_UnderAppData_StoredWithVariable`
  - `EditWatchedFolder_StartsAtExpandedOldFolder`
  - `EditWatchedFolder_DuplicateOfOtherEntryDifferentCase_NothingSaved`
  - `EditWatchedFolder_SameFolderViaVariableForm_NothingSaved`
  - `EditWatchedFolder_Cancelled_NothingSaved`
  - `EditWatchedFolder_SaveThrows_OldRestoredAndError`
  - Verification: the 7 tests pass, suite green.

## View

- [ ] **6. `MainWindow.axaml` bindings and buttons.** Selected folders `ListBox`: `SelectedItem="{Binding SelectedFolder}"`. Header rows: `Select Folders...` · `Edit Folder...` · `Remove Folder`; `Add Watched Folder...` · `Edit Watched Folder...` · `Remove Watched Folder`, bound to the new commands.
  - Verification: `dotnet build VecTool.sln` green (compiled bindings catch wrong names), `dotnet test VecTool.sln` green.

## Docs

- [ ] **7. Docs and backlog.** `.doc/USER_GUIDE.md` Folders tab: edit and remove for both lists. `ChangeLog.md`: entry. `.doc/plans-issues.md`: remove the line "main form: actual: cannot edit/remove Selected folders and watched folders."; add a backlog line for unifying the duplicate rules of the two lists (spec §4), if not already there.
  - Verification: the three files show the changes in `git diff`.

## Manual check

- [ ] **8. Guided manual check (manual, with the user).** Prepare per spec §5: build, check the app is not running, generate folders `a`, `b`, `c`, `d` (+ one for the watched-folder edit) under the Generated folder of the manual-check base; write `manual-check.md`. User creates profile `manual-check-folders`, runs the steps (edit `b`→`d`, remove `a`, edit watched folder, edit a folder deleted on disk, restart).
  - Verification: `%APPDATA%\VecTool\vectorStoreFolders.json` shows `FolderPaths` `[d, c]` and the new `WatchedFolders` for `manual-check-folders`; no ERROR line in `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`; picker on a missing folder opened without a crash. Outcome recorded in `manual-check.md`. Clean up: profile removed in the app, generated folders deleted with the user's approval.
