# Todo — Avalonia parity S4 (Recent Files tab + watched folders)

Spec: `spec.md` (+ `spec-review.md`, R1–R17 already folded in). Branch: `feature/avalonia-parity-s4`. Plain NUnit 4 + Shouldly + NSubstitute (no Example Mapping, 14a). Test names grouped by the rule names of spec §5. Each task ends green: `dotnet build VecTool.sln` + the named test project(s).

Placement decision (spec §2 left it to Phase 2): `FileSystemFolderWatcher` and `WatchedFileSystem` live in `VecTool.Studio.ViewModels/RecentFiles/IO/` (plain `System.IO`, `net10.0`, no Avalonia), so `VecTool.Studio.Tests` (`net10.0`) can run the watcher integration tests without referencing the `net10.0-windows` Avalonia app. `RecentFilesViewModel` and `WatchedFolderService` still use only the seams.

## A. Libraries (`Configuration`, `RecentFiles`)

- [x] **T1 `VectorStoreConfig.WatchedFolders`.** Property with null-normalizing setter, `Clone()` copies it (new list instance). Tests first in `UnitTests/Configuration/VectorStoreConfigPersistenceTests.cs` (Profile.WatchedFolders): round trip, JSON without the property → empty, JSON `null` → empty, `Clone` copies into another instance.
  - **Verification:** the 4 new tests green; existing `VectorStoreConfigPersistenceTests` green.
- [x] **T2 `RecentFilesManager` I/O lock.** `Save()` serializes and writes under `_ioGate` (R1). Test `UnitTests/RecentFiles/RecentFilesManagerConcurrencyTests.cs` (Manager.Concurrency): two threads register 50 files each (`MaxCount` ≥ 100) → no exception, the saved JSON holds all 100.
  - **Verification:** concurrency test green, repeated 5× (`--filter` on the class) without a failure.
- [x] **T3 `RegisterGeneratedFiles` batch.** `RecentFileRegistration` record; `IRecentFilesManager.RegisterGeneratedFiles(IEnumerable<RecentFileRegistration>)`; implementation: replace/add under the list lock, enforce policies once, save once (R5). Add the member to the four fakes (`MockRecentFilesManager`, `NoopRecentFilesManager`, `RecentFilesPanelLayoutTests.MockRecentFilesManager`, the fake in `RecentFilesPanelTests.cs`). Test: 3 entries → one store write, policies enforced once; an existing path is replaced, not duplicated.
  - **Verification:** `dotnet build VecTool.sln` green; `dotnet test UnitTests/UnitTests.csproj` → only the 5 known red tests fail.

## B. Pure helpers (`VecTool.Studio.ViewModels/RecentFiles/`)

- [x] **T4 `PathUtil`.** `TryNormalize`, `IsUnderOrEqual`. Tests `PathUtilTests` (Path.Util): case/trailing separator equal, `C:\a\bc` not under `C:\a\b`, drive root, UNC, relative/empty/invalid → `null` / no match.
  - **Verification:** `PathUtilTests` green.
- [x] **T5 `ProjectResolver`.** Two passes per spec §3.2. Tests `ProjectResolverTests` (Project.Resolve): all 8 examples of spec §5.
  - **Verification:** `ProjectResolverTests` green.
- [x] **T6 `WatchedFileFilter`.** Patterns, defaults, temp-file exclusion. Tests `WatchedFileFilterTests` (Watch.Filter): all examples of spec §5.
  - **Verification:** `WatchedFileFilterTests` green.

## C. Seams and profile ViewModel

- [x] **T7 Seam interfaces.** `Seams/IFileShellService`, `IFolderWatcher`, `IUiDispatcher`, `IWatchedFileSystem` (signatures per spec §2). Test fakes: synchronous `FakeUiDispatcher`, `FakeWatchedFileSystem` (in-memory files with length/timestamp, throwing folders), `FakeFolderWatcher` (records `Watch` calls, raises `FilesChanged`).
  - **Verification:** ViewModels and Studio test projects build.
- [x] **T8 `FolderProfileViewModel`: `ProfilesChanged` + `AllProfiles` + rollback helper.** Save-with-rollback helper (backlog D5) used by create, remove, add exported folder; `ProfilesChanged` after each successful save. Tests (Profile.ProfilesChanged): the three operations raise it; failed save → not raised, state rolled back.
  - **Verification:** new tests + all existing `FolderProfileViewModelTests` green.
- [x] **T9 Watched folders in the profile ViewModel.** `WatchedFolders`, `SelectedWatchedFolder`, `AddWatchedFolderCommand`, `RemoveWatchedFolderCommand`, reload on profile switch. Tests (Profile.AddWatchedFolder, Profile.RemoveWatchedFolder, Profile.SwitchProfile): all examples of spec §5.
  - **Verification:** the new tests green; `FolderProfileViewModelTests` all green.

## D. Watcher and watched-folder service

- [x] **T10 `WatchedFileSystem` + `FileSystemFolderWatcher`** (`RecentFiles/IO/`). Enumeration skips excluded folder names and inaccessible folders; `GetTimestamp` = max(creation, last write). Watcher per spec §3.3 (debounce 500 ms, max wait 5 s, both constructor parameters). Integration tests `FileSystemFolderWatcherTests` in a temp folder (Watcher.Debounce), short debounce values: 3 quick writes → one batch with 3 distinct paths; rename → new path; continuous writes → a batch by the max wait; `Watch` with a new set → no events from the old folder; `Dispose` → no more events.
  - **Verification:** `FileSystemFolderWatcherTests` green 3 runs in a row (timing-sensitive; note any flake).
- [x] **T11 `WatchedFolderService`: worker, folders, register.** Serial worker, UI-thread snapshot, `Start`, `ProfilesChanged`, `FilesChanged` → `RegisterFiles`, `FilesRegistered`, `Dispose`. Tests (Watch.Folders, Watch.Register, Watch.Time): all examples of spec §5. Tests wait on the worker through a test hook (e.g. `Task WhenIdleAsync()` internal + `InternalsVisibleTo`), never `Thread.Sleep`.
  - **Verification:** the new tests green.
- [x] **T12 `WatchedFolderService`: scan.** Retention window, already-listed skip, `MaxCount` cap, list-full skip, excluded folders, folder error, scan of new folders only, cancellation on removal and on `Dispose`, one `FilesRegistered` per scan. Tests (Watch.Scan): all examples of spec §5.
  - **Verification:** `WatchedFolderServiceTests` all green.

## E. Recent files list ViewModel

- [x] **T13 `RecentFileItemViewModel` + list build + filters.** Rows (project resolved, `Exists` cached, invariant `SizeText`/`GeneratedText`, `TypeText`/`DisplayType` mapping), `FilterText`, `ProjectFilters`, `SelectedProjectFilter`, `StatusText`. Tests (List.Row, List.Filter, List.ProjectFilters).
  - **Verification:** the new tests green, incl. the `hu-HU` / `en-US` row tests.
- [x] **T14 Refresh.** Coalesced requests via `IUiDispatcher`, `IsBusy` true→false trigger, `FilesRegistered` trigger, deferral while `IsDragging`, selection restore by path. Tests (List.Refresh): all examples of spec §5.
  - **Verification:** the new tests green.
- [x] **T15 Commands, drop, drag paths.** `RefreshCommand`, `OpenFileCommand`, `ShowInExplorerCommand`, `CopyPathCommand`, `RemoveCommand` (messages and titles per spec §3.4, LogCtx scope `CommandName`); `AddDroppedFiles`; `GetDragPaths`. Tests (List.Commands, List.Drop, List.DragPaths).
  - **Verification:** `RecentFilesViewModelTests` all green.
- [x] **T16 `MainWindowViewModel` exposes `RecentFiles`.** New constructor parameter; adapt `MainWindowViewModelTests` setup.
  - **Note (Phase 3):** the Studio app builds but does not start until T19 registers `RecentFilesViewModel` and its dependencies.
  - **Verification:** `dotnet test VecTool.Studio.Tests` all green.

## F. Studio app (thin wrappers and view; covered by the manual check)

- [x] **T17 Package `Avalonia.Controls.DataGrid` 11.3.10** (approved 14b; **network restore — stop and ask before running it**). csproj reference + `App.axaml` theme include.
  - **Verification:** `dotnet restore` + `dotnet build VecTool.sln` green; version matches the other Avalonia packages.
- [x] **T18 Spike: drag out with the new `DataTransfer` API.** Minimal drag of one `.md` file from a throwaway control (not committed if it fails): into Explorer and into a browser chat window, done by the user. Fallback per spec §3.5 (obsolete `DataObject` + `DataFormats.Files`).
  - **Verification:** the user confirms both drops; the chosen API is noted here.
  - **Done (2026-12-16):** the user confirmed both drops (Explorer folder, browser chat). Chosen API: new `DataTransfer` + `DataTransferItem.CreateFile(IStorageFile)` + `DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Copy)`; no CS0618. Spike code removed, not committed.
- [x] **T19 Services.** `AvaloniaFileShellService`, `AvaloniaUiDispatcher`; `App.config` (`recentFilesMaxCount` 200, `watchedFilePatterns`); `ServiceProviderFactory` registrations (seams, one `RecentFilesConfig` shared with the manager factory, `TimeProvider.System`, `WatchedFileFilter`, `WatchedFolderService`, `RecentFilesViewModel`); `App.axaml.cs` calls `WatchedFolderService.Start()` after the main window is set.
  - **Verification:** `dotnet build VecTool.sln` green, no new warnings in Studio.
- [x] **T20 Views.** `MainWindow.axaml` `TabControl` (Recent Files first + selected, Main with the watched folders list and its two buttons); `Views/RecentFilesView.axaml(.cs)` (filter box, project combo, Refresh, sortable multi-select `DataGrid`, status line, context menu, drag out, drop in, double-tap on rows only, right-click selects the row, `missing` row class); `Views/FileTypeBrushConverter` (WinForms colours).
  - **Note (Phase 3):** the view must feed `SelectedRows` and reselect on `SelectionRestored`; check how the `ComboBox` shows the `null` item ("All projects").
  - **Verification:** `dotnet build` green; Studio starts: Recent Files tab first with the real list (smoke run by Claude: process starts and the log shows the watched-folder service started, no exception).
  - **Done (2026-12-16):** build green, no new warnings; smoke run: log shows "MainWindow created and assigned" + "Watched folder service started", no ERROR/exception. Cells take the row colour through a `DataGridCell` style bound to `$parent[DataGridRow].Foreground` (theme-independent). `ComboBox` null item: `ItemTemplate` with `TargetNullValue='All projects'` + `PlaceholderText`; how it looks is checked in T23. A left press on a row of a multi-selection keeps the selection (collapses on release without drag), so several files can be dragged out. Drops are ignored while our own drag runs.

## G. Docs and closing

- [x] **T21 Docs.** `.doc/USER_GUIDE.md` (Studio Recent Files + watched folders, recommend specific folders such as `.doc`, WinForms trims the shared list to 30), `ChangeLog.md`, `CLAUDE.md` project line (S4 done), `.doc/plans-issues.md` (column width / font size persistence item).
  - **Verification:** entries present; no stale "no tab UI" text in `CLAUDE.md`.
- [x] **T22 Full regression.** `dotnet test VecTool.sln`; only the 5 known red `UnitTests` may fail.
  - **Verification:** counts reported against the baseline (UnitTests 511 pass / 3 skipped / 5 fail; Studio tests as on `master` + new; Docx 3; Pdf 3).
  - **Done (2026-12-16):** UnitTests 519 pass / 3 skipped / 5 fail (the 5 known: `ConvertSelectedFoldersToMDTests` x2, `MarkdownExportHandlerMockTests` x3); `VecTool.Studio.Tests` 160 pass; Docx 3; Pdf 3. +8 UnitTests from T1-T3.
- [x] **T23 (manual, with the user) Guided manual check.** Prepare per spec §5 and the Generated-folder rule: backups `*.s4-backup` of `vectorStoreFolders.json` and `recentFiles.json` (user approval), scratch folder `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched\`, test profile `vt-s4-check`; write `manual-check.md` with the steps of spec §5 "Proves".
  - **Verification:** new `note.md` in the watched folder → row "note.md", Project `vt-s4-check` within ~1 s; `x.txt` and `bin\x.md` → no row; file written while Studio is closed appears after restart; the Studio log shows the registrations; drag out works into Explorer and a browser chat. Outcome recorded in `manual-check.md`.

## H. Follow-ups from the manual check (spec §7)

- [x] **T24 Project filter options (M1, R-a).** `ProjectFilterOption` record, options from the rows, selection by name, null → All; update the existing List.Filter / List.ProjectFilters tests; view `ComboBox` shows `Display` (no `TargetNullValue`, no placeholder).
  - **Verification:** `RecentFilesViewModelTests` green.
- [x] **T25 Drop while filtered (M2).** `Background="Transparent"` on the view's root panel and the grid; "hidden by the filter" status after a drop. Tests (List.Drop).
  - **Verification:** new tests green; `dotnet build` green.
- [x] **T26 Command log (M3) + filter clear button (R-b).** Info line per command and drop; `Classes="clearButton"` on the filter box.
  - **Verification:** `dotnet build VecTool.sln` green; `VecTool.Studio.Tests` green.
- [x] **T27 Environment variables in watched folders (R-c).** `PathUtil` expand + `ContractKnownFolders`; `AddWatchedFolder` stores the contracted form. Tests (Path.Util, Profile.AddWatchedFolder).
  - **Verification:** new tests green; `FolderProfileViewModelTests`, `WatchedFolderServiceTests`, `ProjectResolverTests` green.
- [x] **T28 Docs + full regression.** `USER_GUIDE.md` (`%APPDATA%` form, "hidden by the filter", project list from rows), `CHANGELOG.md`; `dotnet test VecTool.sln`, only the 5 known red.
  - **Verification:** counts reported.
  - **Done (2026-12-16):** UnitTests 519 pass / 3 skipped / 5 fail (the 5 known); `VecTool.Studio.Tests` 177 pass (+17 since T22); Docx 3; Pdf 3. `USER_GUIDE.md` + `CHANGELOG.md` updated.
- [x] **T30 Re-check fixes (M4, M5).** Status text `"{shown} of {all} files shown ({n} added, hidden by the filter)"`; worker continuation queued under `ExecutionContext.SuppressFlow()`. Test Watch.Worker (red before the fix, green after).
  - **Verification:** `VecTool.Studio.Tests` 178 green, 3 runs in a row.
- [x] **T29 (manual, with the user) Re-check M1, M2, R-a, R-b, R-c** (steps appended to `manual-check.md`), then close T23 and clean up (restore `recentFiles.json` from the backup, delete the scratch folder and the backups, with approval).
  - **Verification:** "All projects" visible as the first item; drop with a filter on is accepted (status says hidden when it is); the project list holds only projects with rows; the clear button empties the filter; a watched folder under `%APPDATA%` shows as `%APPDATA%\...` and is still watched (log "Registered").
  - **Done (2026-12-16):** all items confirmed (see `manual-check.md`, final re-check); cleanup done.

## I. Follow-ups from the QA review (review.md, accepted 2026-12-16)

- [x] **T31 Atomic write of `recentFiles.json` (F1).** `FileRecentFilesStore.Write` writes to `{path}.{processId}.tmp` in the same folder, then `File.Move(tmp, path, overwrite: true)`; on failure the temp file is deleted (best effort) and the old file stays. Tests in `FileRecentFilesStoreTests`: overwrite keeps only the new content and leaves no temp file; a failed write (temp path blocked by a directory) throws `IOException` and keeps the old content.
  - **Verification:** `FileRecentFilesStoreTests`, `RecentFilesManager*Tests` green.
  - **Done (2026-12-16):** 107 `RecentFiles` tests green; the failed-write test is red against the old direct write.
- [x] **T32 Drag out cannot end the app (F4).** `RecentFilesView.OnGridPointerMoved`: `try/catch` around `DoDragDropAsync`, error logged (`ILogger<RecentFilesView>` from the app's service provider); `IsDragging` still reset in `finally`.
  - **Verification:** `dotnet build VecTool.sln` green; full regression: only the 5 known red `UnitTests`.
  - **Done (2026-12-16):** build green; UnitTests 521 pass / 3 skipped / 5 fail (the 5 known); `VecTool.Studio.Tests` 178; Docx 3; Pdf 3.

## J. Follow-ups from the DRY/SOLID analysis (dry-solid.md, accepted 2026-12-16: D1, D2, D3, D5)

- [x] **T33 Registration factory (D1).** New static `RecentFileRegistrations.Create(IWatchedFileSystem files, string path, IReadOnlyList<string> sources, DateTimeOffset generatedAt, RecentFileType? type = null)` in `VecTool.Studio.ViewModels/RecentFiles/`: type from `MapExtensionToType(extension, name)` when `type` is null, length via `GetLength` with `IOException`/`UnauthorizedAccessException` → 0, `GeneratedAtUtc = generatedAt.UtcDateTime`. Tests `RecentFileRegistrationsTests`: type mapped from the name; given type kept; length read; unreadable length → 0; time stored as UTC.
  - **Verification:** new tests green.
- [x] **T34 Use the factory (D1, review F7).** `WatchedFolderService.TryCreateRegistration` keeps its root lookup, "existing entry keeps type and sources" and timestamp fallback, and calls `Create`. `RecentFilesViewModel` gets `TimeProvider` (constructor; `MainWindowViewModelTests`, `RecentFilesViewModelTests`, DI unchanged as `TimeProvider` is registered) and `AddDroppedFiles` calls `Create(..., _time.GetUtcNow())`. New test: a dropped file gets the fake `TimeProvider` time.
  - **Verification:** `VecTool.Studio.Tests` green.
- [x] **T35 Command helper (D2).** `RecentFilesViewModel.RunOnSelectedAsync(string commandName, string failure, Func<string, Task> action)`: LogCtx scope, `SelectedItem?.FilePath` null check, `try`/`catch` → `LogError` + error dialog `"{failure}:\n{ex.Message}"`. `OpenFile`, `ShowInExplorer`, `CopyPath`, `Remove` use it; the file / folder missing checks stay in their lambdas; dialog texts unchanged.
  - **Verification:** existing `RecentFilesViewModelTests` (List.Commands) green without changes.
- [x] **T36 Single register delegates to batch (D3).** `RecentFilesManager.RegisterGeneratedFile` builds one `RecentFileRegistration` (`generatedAtUtc ?? DateTime.UtcNow`) and calls `RegisterGeneratedFiles`.
  - **Verification:** `UnitTests` `RecentFiles*` tests green.
- [x] **T37 One folder exclusion rule (D5).** New static `ExcludedFolderRule` in `VecTool.Studio.ViewModels/RecentFiles/`: `AlwaysExcluded` (`.git`, `node_modules`, moved from `WatchedFolderService`), `IsExcludedName(string folderName, IEnumerable<string> names)` (case ignored), `IsUnderExcludedFolder(string root, string path, IEnumerable<string> names)` (folder segments below the root only). `WatchedFileSystem.EnumerateFiles` uses `IsExcludedName`, `WatchedFolderService` uses `AlwaysExcluded` and `IsUnderExcludedFolder`. Tests `ExcludedFolderRuleTests`: name match case ignored; file directly in the root never excluded; excluded segment above the root ignored; excluded file name (not folder) not excluded.
  - **Verification:** new tests and `WatchedFolderServiceTests` green.
- [x] **T38 Full regression + docs.** `dotnet test VecTool.sln`, only the 5 known red `UnitTests`; `dry-solid.md` §5 outcome; `CHANGELOG.md` line. No manual check: behaviour unchanged, covered by tests.
  - **Verification:** counts reported.
  - **Done (2026-12-16):** UnitTests 521 pass / 3 skipped / 5 fail (the 5 known); `VecTool.Studio.Tests` 190; Docx 3; Pdf 3. `CHANGELOG.md` does not exist in the repo, so no line was added.
