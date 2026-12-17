# 001 — Selected folders edit/remove

Source: `.doc/plans-issues.md` (backlog), 2026-12-17.

> main form: actual: cannot edit/remove Selected folders and watched folders.

## State of the code (2026-12-17)

- `VecTool.Studio.ViewModels/FolderProfileViewModel.cs`:
  - Selected folders (`SelectedFolders`, persisted in `VectorStoreConfig.FolderPaths`): only `AddFolderCommand`. No selection property, no remove, no edit.
  - Watched folders (`WatchedFolders`, `VectorStoreConfig.WatchedFolders`): add + `RemoveWatchedFolderCommand` (single selection, no confirm, added in S4). No edit.
- `VecTool.Studio/MainWindow.axaml` lines 74-87: the two `ListBox`es and their buttons.
- Duplicate checks differ: selected folders compare ordinal on the raw path; watched folders normalize (`PathUtil.TryNormalize`), compare case-insensitive and store `%APPDATA%\...` contracted (`PathUtil.ContractKnownFolders`).
- Save: `TrySaveAsync(rollback, failure)` saves all profiles, rolls back and shows an error on failure.

## Decisions

User, 2026-12-17:
- Edit = re-pick with the folder picker (starts at the old folder, replaces at the same position), for both lists.
- Remove on Selected folders = single row, no confirm (like Remove Watched Folder).
- No Example Mapping; plain NUnit tests in `VecTool.Studio.Tests`.
