# Review — Selected folders edit/remove (Phase 4)

Branch `feature/selected-folders-edit-remove` vs `master`. Reviewed 2026-12-17.

## Summary & verdict

**Ready.** The diff matches `spec.md`. Build: 0 errors. Tests: `VecTool.Studio.Tests` 212 pass, `UnitTests` 506 pass / 3 skipped (the skips are old). Guided manual check passed (see `manual-check.md`). No blocking findings; two minor ones below.

## Spec compliance

- [x] `SelectedFolder` property, cleared in `ApplySelection`
- [x] `EditFolderCommand`, `RemoveFolderCommand`, `EditWatchedFolderCommand` with `CanExecute`
- [x] Shared `ReplaceAtAsync` helper (replace, select, save, rollback at same index)
- [x] Selected folders keep the ordinal duplicate rule; Watched folders normalize and ignore case
- [x] Watched folder stored contracted (`%APPDATA%\...`)
- [x] Save failure: rollback and error dialog; picker cancel, same folder, duplicate: nothing saved
- [x] `MainWindow.axaml`: `SelectedItem` binding and three new buttons
- [x] `.doc/USER_GUIDE.md`, `Configuration/ChangeLog.md`, backlog line removed
- [x] Tests listed in spec §5 exist (`FolderProfileViewModelTests.cs`)

## Manual check

Ran 2026-12-17 with the user: passed. Edit, remove, edit watched folder, missing-folder picker and restart persistence confirmed; the log shows `EditFolder`, `RemoveFolder`, `EditWatchedFolder` each saving once, no new ERROR. Test data `vt-manual-check` deleted with the user's approval.

## Findings

| # | Severity | Finding | Proposal |
|---|---|---|---|
| 1 | None | Backlog line for unifying the two lists' duplicate rules: already exists in `.doc/plans-issues.md` line 6. | Nothing to do. |
| 2 | Info | `EditFolderAsync` / `EditWatchedFolderAsync` compute `index` before the modal picker opens. If the list changed meanwhile the index could be stale. The picker is modal and all code runs on the UI thread, so it cannot happen today. | Accept. |
| 3 | Info | Watched-folder duplicate check also matches the edited entry itself (spec said "other entries"). The result is the same: picking the same folder is a no-op. | Accept, spec wording is looser than the code. |

## As-built diagram

Same as spec §6 (edit flow); no deviation. Only difference: the duplicate check in `EditWatchedFolderAsync` covers all entries including the edited one (finding 3).

## Follow-ups

- None.
- Phase 5 (test review) is optional: no Example Mapping in this feature, so it adds little.
