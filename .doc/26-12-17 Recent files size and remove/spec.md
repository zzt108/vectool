# Spec — Recent Files: size and multi-row remove

## 1. Context & Goal

- **Size:** `MDHandler.ExportSelectedFolders` reads `FileInfo.Length` while its `StreamWriter` is still open, so buffered text is not on disk yet. Confirmed by a failing test (2026-12-17).
- **Remove:** `RecentFilesViewModel.RemoveAsync` runs through `RunOnSelectedAsync`, which uses `SelectedItem` only and ignores `SelectedRows`.

Goal: the registered size equals the final file size; "Remove" removes every selected row.

## 2. Affected Files

- `Handlers/MDHandler.cs`
- `VecTool.Studio.ViewModels/RecentFiles/RecentFilesViewModel.cs`
- `UnitTests/Handlers/ConvertSelectedFoldersToMDTests.cs` (red test already added)
- `VecTool.Studio.Tests/RecentFilesViewModelTests.cs`
- `.doc/plans-issues.md` (remove the two entries)

## 3. Architecture & Data Flow

- `MDHandler`: give the writer an explicit `using (...) { }` block around steps 2–5, so it is closed before step 6 registers the file.
- `RecentFilesViewModel.RemoveAsync`: targets are `SelectedRows`; when it is empty, `SelectedItem`. Take the path list before removing, call `IRecentFilesManager.RemoveFile` per path, then one `RequestRefresh()`. Errors are logged and shown as today.
- Open, Show in Explorer and Copy path stay single-row.
- No interface change.

## 4. Edge Cases & Risks

- Nothing selected: no-op.
- `SelectedRows` empty, `SelectedItem` set: the one row is removed.
- `RemoveFile` saves the list on every call. Up to 200 saves on the UI thread in the worst case; accepted (a batch method would change the interface).
- A failure mid-loop: earlier rows stay removed, the error is shown, the list is still refreshed.
- Entries already stored with size 0 keep it until the file is exported again.

## 5. Verification Strategy — Rules & Examples

- `ExportSelectedFoldersToMarkdown_ShouldRegisterTheFinalFileSize` (red now).
- `Commands_Remove_MultipleSelected_RemovesAll`: 3 rows, 2 selected → 2 `RemoveFile` calls, 1 row left.
- Existing `Commands_Remove_RemovedAndRefreshed` covers the single-row fallback.
- Example Mapping: not used (proposed).
- Manual check: MD export, then the entry shows a non-zero size equal to Explorer's; select two rows, Remove, both disappear.

## 6. Diagrams

```plantuml
@startuml
start
:Remove command;
if (SelectedRows empty?) then (yes)
  :targets = SelectedItem;
else (no)
  :targets = SelectedRows;
endif
:RemoveFile for each target;
:RequestRefresh once;
stop
@enduml
```

```plantuml
@startuml
MDHandler -> StreamWriter : write XML
MDHandler -> StreamWriter : Dispose (flush)
MDHandler -> FileInfo : Length
MDHandler -> RecentFilesManager : RegisterGeneratedFile
@enduml
```
