# QA Review — Avalonia parity S4: Recent Files tab + watched folders

Date: 2026-12-16 · Branch: `feature/avalonia-parity-s4` (HEAD `56afc04`) · Base: `master` · Diff: 56 files, +4267 / −48.

## 1. Summary & Verdict

**Verdict: ready to merge after F1 (or with F1 accepted as a backlog item).** The implementation follows `spec.md` §1–§7 closely; all spec rules have tests; build is green, no new compiler warnings from S4; the guided manual check ran and passed (including the re-check of the §7 changes).

One medium risk (F1): `recentFiles.json` is written non-atomically, and since S4 a background worker writes it too; an exit during a save can leave a truncated file, which the next start reads as an empty list and then overwrites. The store code is older than S4, but S4 makes the window larger (scan at startup, watcher batches).

**Tests (2026-12-16, `dotnet test VecTool.sln`):**

| Project | Pass | Fail | Skip |
|---|---|---|---|
| `UnitTests` | 519 | 5 (the 5 known: `ConvertSelectedFoldersToMDTests` x2, `MarkdownExportHandlerMockTests` x3) | 3 |
| `VecTool.Studio.Tests` | 178 | 0 | 0 |
| `Export.Docx.Tests` | 3 | 0 | 0 |
| `Export.Pdf.Test` | 3 | 0 | 0 |

Warnings: the two warnings in files S4 touched (`MockRecentFilesManager.cs:16` CS8620, `FolderProfileViewModelTests.cs:80` CS8625) come from older commits (git blame), not from S4.

**Guided manual check:** ran with the user (T23), findings M1–M5 and requests R-a–R-c were fixed (spec §7, T24–T30) and re-checked (T29); all items confirmed, cleanup done (`manual-check.md`). It covered what the tests cannot: drag out into Explorer and a browser chat, drop in, double-click, right-click selection, context menu, sorting by value, watcher pick-up within ~1 s, scan of files written while Studio was closed, `bin\` exclusion, project filter.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §2 `RecentFilesManager` `_ioGate`, `RegisterGeneratedFiles`, `RecentFileRegistration` | ✅ | Fakes updated |
| §2 `VectorStoreConfig.WatchedFolders` (null-normalizing setter, `Clone`) | ✅ | Tests in `VectorStoreConfigPersistenceTests` |
| §2 Seams `IFileShellService`, `IFolderWatcher`, `IUiDispatcher`, `IWatchedFileSystem` | ✅ | |
| §2 `FileSystemFolderWatcher`, `WatchedFileSystem` in `VecTool.Studio/Services/` | ⚠️ deviation | Live in `VecTool.Studio.ViewModels/RecentFiles/IO/` (net10.0) so the integration tests reach them without referencing the Avalonia app; the spec left this to Phase 2. Accepted |
| §3.2 Project resolution (two passes, `PathUtil`, `null` on no match) | ✅ | |
| §3.3 Serial worker, snapshot on UI thread, cancellation of removed folders, scan limits, batch register, `FilesRegistered` | ✅ | |
| §3.3 `WatchedFileFilter`, debounce 500 ms / max wait 5 s, late events of stopped watchers ignored | ✅ | |
| §3.4 Rows, coalesced refresh, deferred while dragging, selection restore, commands + messages | ✅ | |
| §3.4 `ProjectFilters` from profile names | superseded | §7 M1/R-a: options from the rows' projects, `ProjectFilterOption` record |
| §3.5 Drag out (`DataTransfer`, files resolved ahead), drop in, double-tap on rows only, right-click selects | ✅ | Spike (T18) confirmed the new API; no fallback needed |
| §3.5 Row colours + missing style | ✅ | `LoadingRow` sets the class and the foreground |
| §4 Disposal of watcher and service on exit | ✅ | But see F1: dispose does not wait for a running save |
| §5 All rule rows have tests | ✅ | View code-behind and `AvaloniaFileShellService` only by the manual check (as planned) |
| §7 M1–M5, R-a–R-c | ✅ | Tests for Path.Util contract/expand, ProjectFilters, Drop status, Watch.Worker |
| Docs: `USER_GUIDE.md`, `CHANGELOG.md`, `plans-issues.md`, `CLAUDE.md` project line | ✅ | Spec says `ChangeLog.md`; the file is `.doc/CHANGELOG.md` |

## 3. Findings

| ID | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| F1 | **Medium** | `RecentFiles/FileRecentFilesStore.cs` `Write` (`File.WriteAllText`), `WatchedFolderService.Dispose`, `RecentFilesJson.FromJson` | The write is not atomic. Since S4 the worker saves in the background (startup scan, watcher batches); on exit `Dispose` cancels but does not wait for a running save, and the process can end mid-write. The next start: `FromJson` swallows the parse error and returns an empty list; the next save then overwrites the file. Result: the whole recent files list is lost (shared with WinForms). | Write to `recentFiles.json.tmp`, then `File.Move(tmp, path, overwrite: true)` (atomic on NTFS, same folder). Optional: `Dispose` waits for the worker tail with a short timeout (e.g. 2 s). Test: store write leaves the old file when the write fails. |
| F2 | Low | `WatchedFolderService.Register` | `RegisterGeneratedFiles` (JSON serialize + disk write) runs inside `lock (_gate)`. The UI thread takes the same lock in `QueueSnapshot`/`Enqueue` (profile changes), so a slow disk stalls the UI for the length of one save. | Keep the "not cancelled" check atomic with a cheaper construct: take the alive list under the lock, set a flag, register outside; or accept (a 200-entry JSON is small). |
| F3 | Low | `RecentFilesViewModel.Rebuild`, `PathUtil.IsUnderOrEqual` | Every rebuild runs on the UI thread: `FileExists` per row (up to 200) and project resolution, which normalizes both paths on every comparison (`ExpandEnvironmentVariables` + `GetFullPath`). An unreachable network path in the list can freeze the UI for seconds. Spec §3.4 accepted `Exists` at refresh. | Backlog: compute rows off the UI thread and post the result; normalize profile roots once per rebuild. |
| F4 | Low | `RecentFilesView.OnGridPointerMoved` (`async void`) | An exception from `DragDrop.DoDragDropAsync` escapes an `async void` handler and ends the app. | `try/catch` around the drag, log the error. |
| F5 | Low | `RecentFilesView.ResolveDragFilesAsync` | Storage files are resolved asynchronously after a selection change; a drag started before that finishes silently does nothing (`files.Count == 0`). Not seen in the manual check. | Accept, or fall back to resolving at drag time when the cache is empty (costs the "nothing awaited before DoDragDropAsync" rule, so only as a retry on the next move). |
| F6 | Nit | `RecentFilesView._dragFiles` | `IStorageFile` is `IDisposable`; resolved files are never disposed. | Dispose the old list when it is replaced. |
| F7 | Nit | `RecentFilesViewModel.AddDroppedFiles` | Uses `DateTime.UtcNow` (the service uses `TimeProvider`); the error dialog is fire-and-forget (`_ = ShowMessageAsync`). | Inject `TimeProvider`; harmless as is. |
| F8 | Nit | `WatchedFolderService.FolderState` | `CancellationTokenSource` is never disposed (no timer, so no real leak). | Dispose on removal / in `Dispose`. |
| F9 | Nit | `FolderProfileViewModel.AddWatchedFolderAsync` / `RemoveWatchedFolderAsync` | Rollback after the awaited save touches `WatchedFolders` (the selected profile's view list); if the profile was switched during the save, the rollback edits the other profile's view list. Save is quick and local, so practically unreachable. | Accept. |

No memory leaks found in the long-lived parts: watchers are stopped before re-creation and on dispose, late events of stopped watchers are ignored, singletons subscribe once.

## 4. Missing Tests

- F1 has no test (store behaviour on a failed / interrupted write).
- `Dispose` while a save is running: not tested (worker tail is not awaited by design).
- View code-behind (`RecentFilesView`), `AvaloniaFileShellService`, `FileTypeBrushConverter`: no automated tests; covered by the manual check, as planned in spec §5.

## 5. Recommended Follow-ups

1. **F1** atomic write of `recentFiles.json` (+ optional bounded wait on dispose). Small, in `RecentFiles/`; affects WinForms too (positively).
2. **F4** try/catch in the drag handler. One-liner.
3. Backlog: F3 (rows off the UI thread), F2 (save outside the lock).
4. Nits F6–F9: only if touched anyway.

## 5a. Follow-up outcome (2026-12-16)

The user accepted F1 and F4 for now, the rest went to `.doc/plans-issues.md`; Phase 5 skipped.

- **F1 fixed (T31):** `FileRecentFilesStore.Write` writes `{path}.{processId}.tmp` and replaces the file with `File.Move(..., overwrite: true)`; a failed write keeps the old file. Two new tests.
- **F4 fixed (T32):** the drag-out handler catches and logs errors.
- **F2, F3, F5, F6-F9:** backlog.
- Regression: UnitTests 521 pass / 3 skipped / 5 known fail; `VecTool.Studio.Tests` 178; Docx 3; Pdf 3.

## 6. As-built Diagrams

Component view, as built. Deviation from spec §6: `FileSystemFolderWatcher` and `WatchedFileSystem` are in `VecTool.Studio.ViewModels` (`RecentFiles/IO`), not in the Avalonia app; `RecentFilesViewModel` takes the project list from its rows (§7).

```plantuml
@startuml
title S4 components (as built)
package "VecTool.Studio (Avalonia)" {
  [RecentFilesView] as V
  [AvaloniaFileShellService] as SH
  [AvaloniaUiDispatcher] as UD
  [FileTypeBrushConverter] as BC
}
package "VecTool.Studio.ViewModels" {
  [RecentFilesViewModel] as RVM
  [WatchedFolderService] as WS
  [FolderProfileViewModel] as FP
  [ProjectResolver + PathUtil] as PR
  [WatchedFileFilter] as WF
  [ShellState] as SS
  package "RecentFiles/IO (moved here)" #LightYellow {
    [FileSystemFolderWatcher] as FW
    [WatchedFileSystem] as FS
  }
}
package "Libraries" {
  [RecentFilesManager] as RM
  database "recentFiles.json" as RJ
  database "vectorStoreFolders.json\n(WatchedFolders)" as J
}
V --> RVM : bindings, drop, drag paths
V --> BC
RVM --> RM : read, remove, batch drop
RVM --> PR : project per row,\nfilter options from rows
RVM --> SH : IFileShellService
RVM --> UD : IUiDispatcher.Post(refresh)
RVM --> FS : Exists, length
RVM ..> SS : IsBusy false => refresh
RVM ..> FP : AllProfiles, ProfilesChanged
RVM ..> WS : FilesRegistered
WS --> FW : IFolderWatcher.Watch
FW ..> WS : FilesChanged (debounced)
WS --> FS : enumerate, timestamp
WS --> WF
WS --> RM : RegisterGeneratedFiles (batch)
WS ..> FP : snapshot on ProfilesChanged
RM --> RJ : Save under _ioGate\n(non-atomic write, F1)
FP --> J : save via IProfileStore
@enduml
```

Save path on exit (F1):

```plantuml
@startuml
title F1 - exit during a background save
participant "UI thread" as UI
participant "WatchedFolderService\n(worker)" as W
participant "RecentFilesManager" as M
participant "recentFiles.json" as F
W -> M : RegisterGeneratedFiles(batch)
M -> F : File.WriteAllText (truncate, write...)
UI -> W : Dispose() (cancels, does not wait)
UI -> UI : process exits
note over F : file may be truncated
== next start ==
UI -> M : Load()
M -> F : read -> invalid JSON
M -> M : FromJson -> empty list (error swallowed)
M -> F : next Save overwrites: list lost
@enduml
```
