# Spec — Avalonia parity S4: Recent Files tab + watched folders

Input: `001 Recent files.md` (request, decisions 8a A, 8b A, 8c A+C, 11a A, 11b A, 11c A, 14a–c, 15). Architecture and seams: `.doc/26-12-15 Avalonia parity/spec.md` (S1) and `.doc/26-12-15 Avalonia parity S2/spec.md`. Spec review: `spec-review.md` (R1–R17 accepted 2026-12-16, applied below; R17 only in part: `IUiDispatcher` stays, `IShellService` renamed `IFileShellService`).

## 1. Context & Goal

The Recent Files tab was the main working view in WinForms (~90% of use): export, then drag the file into an AI chat. Studio gets the same tab, plus one new feature: **watched folders**. A profile can list folders (e.g. a repo's `.doc`) that are not exported, only watched; files created or changed there appear in the recent files list. Every list entry shows the **project** (profile) it belongs to, and the list can be filtered by project.

Parity scope (8a A): list with File, Type, Size, Generated, and the new Project column; type colours; missing file grey + italic; text filter; Refresh; sort by value (WinForms sorts the display text, so Size sorts wrong); context menu Open file in default app / Show in Explorer / Copy path to clipboard / Remove from recent list (acts on one row, as WinForms); drag out; drop in; refresh after every action. The Recent Files tab is the first tab and shown at startup.

Beyond WinForms (user, 2026-12-16): watched folders are scanned at startup and when a watched folder is added (§3.3), so files changed while the app was closed appear too; double-click on a row opens the file.

Out of scope: column width and font size persistence (`UiStateConfig`, backlog); Settings tab (S3, backlog); removing an exported folder from a profile (not in Studio yet).

## 2. Affected Files

**`RecentFiles/`**
- `RecentFilesManager.cs` — `Save()` serializes and writes under one I/O lock (`_ioGate`), so concurrent writers (scan, watcher, handlers) never interleave or write a stale snapshot (R1). New `RegisterGeneratedFiles(IEnumerable<RecentFileRegistration>)`: replaces/adds all entries under the list lock, enforces policies once, saves once (R5).
- `RecentFileRegistration.cs` (new) — record `(string FilePath, RecentFileType FileType, IReadOnlyList<string> SourceFolders, long FileSizeBytes, DateTime GeneratedAtUtc)`.
- `IRecentFilesManager.cs` — the new member. Fakes that implement the interface get it: `UnitTests/Fakes/MockRecentFilesManager.cs`, `UnitTests/Fakes/NoopRecentFilesManager.cs`, `UnitTests/UI/RecentFiles/RecentFilesPanelLayoutTests.MockRecentFilesManager.cs`, the fake inside `UnitTests/RecentFiles/RecentFilesPanelTests.cs`.

**`Configuration/`**
- `VectorStoreConfig/VectorStoreConfig.Core.cs` — new `WatchedFolders` property with a null-normalizing setter (`set => _watchedFolders = value ?? new()`; JSON `null` → empty list); `Clone()` copies it. JSON grows by one property; old files load with an empty list. WinForms uses the same class (`MainForm.VectorStoreManagement.cs` saves the loaded objects), so saving from WinForms keeps the list.

**`VecTool.Studio.ViewModels/`**
- `Seams/IFileShellService.cs` (new) — `void OpenFile(string path)`, `void ShowInExplorer(string path)`, `Task CopyTextAsync(string text)`.
- `Seams/IFolderWatcher.cs` (new) — `void Watch(IReadOnlyCollection<string> folders)`; `event EventHandler<IReadOnlyList<string>> FilesChanged` (debounced; full paths, distinct `OrdinalIgnoreCase`); `IDisposable`.
- `Seams/IUiDispatcher.cs` (new) — `void Post(Action action)`.
- `Seams/IWatchedFileSystem.cs` (new) — `IEnumerable<string> EnumerateFiles(string folder, IReadOnlyCollection<string> excludedFolderNames)` (recursive, inaccessible skipped, excluded folder names not entered), `bool FileExists(string path)`, `bool DirectoryExists(string path)`, `long GetLength(string path)`, `DateTimeOffset GetTimestamp(string path)` (max of creation and last write time). Used by `WatchedFolderService` and `RecentFilesViewModel`.
- `RecentFiles/PathUtil.cs` (new, static, pure) — `TryNormalize(string?) : string?` (`Path.GetFullPath`, trailing separator trimmed except on a drive root, `null` for empty, relative or invalid paths) and `IsUnderOrEqual(string path, string root)` (`OrdinalIgnoreCase`, prefix ending on a separator). Shared by `ProjectResolver`, the "longest root" lookup and the duplicate check (R16).
- `RecentFiles/ProjectResolver.cs` (new, static, pure) — project name of an entry (§3.2).
- `RecentFiles/WatchedFileFilter.cs` (new, pure) — constructor `WatchedFileFilter(string? patterns)`; pattern match + temp-file exclusion (§3.3).
- `RecentFiles/WatchedFolderService.cs` (new, `IDisposable`) — keeps the watcher on all profiles' watched folders, scans, registers files, raises `FilesRegistered` (§3.3).
- `RecentFiles/RecentFileItemViewModel.cs` (new) — one row: `FilePath`, `FileName`, `FileType`, `DisplayType` (mapped type, drives the colour), `TypeText`, `SizeBytes`, `SizeText`, `GeneratedAt`, `GeneratedText`, `Project`, `Exists` (cached at refresh).
- `RecentFiles/RecentFilesViewModel.cs` (new) — list, filters, commands (§3.4).
- `FolderProfileViewModel.cs` — `WatchedFolders` collection, `SelectedWatchedFolder`, `AddWatchedFolderCommand`, `RemoveWatchedFolderCommand`; `ApplySelection` reloads `WatchedFolders` on profile change; `AllProfiles` (read-only view, UI thread only) and `event EventHandler? ProfilesChanged` raised after every successful save (create, remove, add exported folder, add/remove watched folder); save-with-rollback helper (backlog D5).
- `MainWindowViewModel.cs` — new constructor parameter `RecentFilesViewModel`, exposed as `RecentFiles`.

**`VecTool.Studio/`**
- `VecTool.Studio.csproj` — package `Avalonia.Controls.DataGrid` 11.3.10 (approved 14b; not in the local NuGet cache, restore needs network).
- `App.axaml` — DataGrid theme include (`avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml`).
- `App.axaml.cs` — after `desktop.MainWindow = ...` resolve `WatchedFolderService` and call `Start()`; it is disposed with the provider on `desktop.Exit`.
- `App.config` — `recentFilesMaxCount` 30 → 200 (11c A); new key `watchedFilePatterns` = `*.md;*.xml`.
- `MainWindow.axaml` — `TabControl`: "Recent Files" (first, selected), "Main" (the current profile/folder panel + watched folders list with "Add Watched Folder" / "Remove Watched Folder").
- `Views/RecentFilesView.axaml(.cs)` (new) — filter box, project combo, Refresh, `DataGrid` (multi-select, sortable columns), status line, context menu; code-behind for drag out, drop in, double-tap, right-click selection, row classes (§3.5).
- `Views/FileTypeBrushConverter.cs` (new) — `RecentFileType` → brush (WinForms colours, `RecentFilesPanel.DataBinding.cs:GetColorForType`).
- `Services/AvaloniaFileShellService.cs` (new) — `Process.Start` with `UseShellExecute`, `explorer.exe /select,"path"`, clipboard via `Func<TopLevel?>` → `TopLevel.Clipboard.SetTextAsync` (no window or no clipboard → log, no-op).
- `Services/FileSystemFolderWatcher.cs` (new) — `IFolderWatcher` (§3.3).
- `Services/WatchedFileSystem.cs` (new) — `IWatchedFileSystem` over `System.IO`.
- `Services/AvaloniaUiDispatcher.cs` (new) — `Dispatcher.UIThread.Post`.
- `Services/ServiceProviderFactory.cs` — register the new seams, `RecentFilesConfig` (one instance, also used by the manager factory), `TimeProvider.System`, `WatchedFileFilter` (reads `watchedFilePatterns` here only), `WatchedFolderService`, `RecentFilesViewModel`.

**Tests**
- `VecTool.Studio.Tests/` (new) — `PathUtilTests.cs`, `ProjectResolverTests.cs`, `WatchedFileFilterTests.cs`, `WatchedFolderServiceTests.cs`, `RecentFilesViewModelTests.cs`, `FileSystemFolderWatcherTests.cs` (integration, temp folder; the test project gets a reference to `VecTool.Studio` only if needed for this class — else the watcher moves to a `net10.0` place the tests can reach; decided in Phase 2).
- `VecTool.Studio.Tests/` (modify) — `FolderProfileViewModelTests.cs` (watched folders, `ProfilesChanged`, switch), `MainWindowViewModelTests.cs` (constructor).
- `UnitTests/Configuration/VectorStoreConfigPersistenceTests.cs` (modify) — `WatchedFolders` round trip, old JSON, JSON `null`, `Clone`.
- `UnitTests/RecentFiles/RecentFilesManagerConcurrencyTests.cs` (new) — concurrent registration, batch registration.

**Docs** — `.doc/USER_GUIDE.md` (Studio Recent Files + watched folders, limits), `ChangeLog.md`, `CLAUDE.md` project line (S4 done), `.doc/plans-issues.md` (UI state persistence item).

## 3. Architecture & Data Flow

### 3.1 Components

- `RecentFilesViewModel` reads `IRecentFilesManager`, `FolderProfileViewModel.AllProfiles` and `IWatchedFileSystem` (row `Exists`, drop, drag paths, open/explorer checks); it never uses `System.IO` directly.
- `WatchedFolderService` is the only class that talks to `IFolderWatcher`. It writes into `IRecentFilesManager` and raises `FilesRegistered`; `RecentFilesViewModel` subscribes and refreshes through `IUiDispatcher.Post`.
- Shell actions go through `IFileShellService`; message boxes through the existing `IDialogService`.
- Refresh after actions (8c A): `RecentFilesViewModel` subscribes to `ShellState.PropertyChanged` and requests a refresh when `IsBusy` turns `false`. `ActionRunner` is the single writer of `IsBusy` and resets it in `finally`, so every action ends with one refresh. No change to `ActionRunner` or the action bodies.

### 3.2 Project resolution (11b A)

`ProjectResolver.Resolve(RecentFileInfo file, IReadOnlyDictionary<string, VectorStoreConfig> profiles) : string?`

- Pass 1 (profiles in name order, `OrdinalIgnoreCase`): the first profile where any entry of `file.SourceFolders` is equal to or under one of its `FolderPaths` or `WatchedFolders`.
- Pass 2, only if pass 1 found nothing: the first profile where `file.FilePath` is under one of its `WatchedFolders`.
- A file path under a profile's exported `FolderPaths` (and no matching source folder) does not match.
- All comparisons through `PathUtil`; paths it cannot normalize are skipped, never thrown.
- No match → `null`; the Project column shows an empty cell.

### 3.3 Watched folders (11a A, 8c C)

- **Data and UI:** `VectorStoreConfig.WatchedFolders` (§2). Main tab: list under the exported folders. Add uses `IDialogService.PickFolderAsync`; the folder is normalized with `PathUtil` and ignored if already listed; saved through the rollback helper. Remove removes `SelectedWatchedFolder` (no confirm: only a list entry is removed; disabled without a selection). Both raise `ProfilesChanged` after a successful save. Switching the profile reloads the list and clears the selection; no profile → empty list.
- **Which folders:** the union of `WatchedFolders` of **all** profiles, normalized, distinct, existing ones only (a missing folder is logged and skipped; it counts as new when it appears later).
- **`WatchedFolderService`** (dependencies: `IFolderWatcher`, `IWatchedFileSystem`, `IRecentFilesManager`, `RecentFilesConfig`, `WatchedFileFilter`, `TimeProvider`, `FolderProfileViewModel`, logger):
  - All work (`Watch`, scans, `RegisterFiles`) runs on **one serial worker** (a queue processed one item at a time). The folder snapshot (immutable list of watched folders + the profiles' excluded folder names) is taken on the UI thread at `Start` and at `ProfilesChanged` and passed to the worker; `AllProfiles` is never read off the UI thread.
  - `Start()`: subscribes to `ProfilesChanged` and `IFolderWatcher.FilesChanged`; queues `Watch(union)` + scan of the whole union.
  - `ProfilesChanged` → queues `Watch(new union)` + scan of the folders not in the set last passed to `Watch`. A running scan of a folder that left the set is cancelled (`CancellationToken`); nothing is registered from it afterwards. Two quick `ProfilesChanged` → the last union wins.
  - `FilesChanged(paths)` → queues `RegisterFiles(paths)`.
  - `Dispose()`: unsubscribes, cancels the worker and running scans, disposes the watcher.
  - **Scan:** enumerate each folder, skipping folder names from the profiles' `ExcludedFolders` plus `.git` and `node_modules`; keep files that pass the filter and whose `GetTimestamp` is inside the retention window (`TimeProvider.GetUtcNow() - RetentionDays`; 0 = no window); take one `GetRecentFiles()` snapshot keyed by path and skip files listed with a `GeneratedAt` at or after their timestamp; sort newest first, take at most `MaxCount`; when the list is full, skip candidates older than its oldest entry; register the rest as **one batch** (`RegisterGeneratedFiles`, one save). Folder errors are logged; the scan goes on.
  - **`RegisterFiles(paths)`:** for each path: skip unless the filter matches, no path segment is an excluded folder name, and the file exists; root = the longest watched folder containing it; if the path is already listed keep its `FileType` and union its `SourceFolders` with `[root]` (an export into a watched folder keeps `Repomix_Xml` and its profile folders); else type = `RecentFileType.Unknown.MapExtensionToType(ext, name)`, source folders `[root]`; size = `GetLength` (0 on IO error); time = `GetTimestamp(path).UtcDateTime` (now on IO error). All as one batch. Errors per file are logged and do not stop the batch.
  - If a scan or a batch registered at least one file → `FilesRegistered` once.
- **`WatchedFileFilter`:** patterns split on `;`, trimmed; empty/null → `*.md;*.xml`; matched against the file name with `FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true)`. Always excluded: names starting with `~$` or `.~`, extensions `.tmp`, `.temp`, `.swp`.
- **`FileSystemFolderWatcher`:** one `FileSystemWatcher` per folder, `IncludeSubdirectories = true`, `NotifyFilter = FileName | LastWrite | Size`, events `Created`, `Changed`, `Renamed` (new path). Paths are collected in a set under a lock; a debounce timer (default 500 ms, constructor parameter) restarted on every event, with a max wait (default 5 s) so continuous writes still flush, emits one `FilesChanged` batch on a thread-pool thread. `Error` (buffer overflow) is logged; no batch. `Watch` stops the old watchers (unsubscribe, `EnableRaisingEvents = false`, dispose) before creating the new ones. `Dispose` does the same and stops the timer. Deletion events are ignored on purpose (the entry turns grey). A directory moved or copied into a watched folder raises only a directory event: its files appear at their next change or at the next start (scan).

### 3.4 `RecentFilesViewModel`

- `Items : ObservableCollection<RecentFileItemViewModel>` — `GetRecentFiles()` (newest first) → rows (project resolved, `Exists` computed once via `IWatchedFileSystem`) → project filter → text filter.
- Refresh: requests are coalesced (one pending flag, one rebuild per dispatcher turn); a rebuild is deferred while a drag is in progress (`IsDragging`, set by the view) and runs when it ends; after a rebuild the selection is restored by `FilePath` (`OrdinalIgnoreCase`).
- `FilterText` — `FileName` contains the text, `OrdinalIgnoreCase`, trimmed; empty = all. Typing filters the cached rows (no rebuild, no disk).
- `ProjectFilters` — a `null` item shown as "All projects" + profile names (rebuilt on `ProfilesChanged`; selection kept if the name still exists, else `null`). `SelectedProjectFilter` changes filter the cached rows.
- `StatusText` — `"{Items.Count} files"`.
- `SelectedItem` (the row the context menu acts on) and the view's multi-selection (drag out only). Remove acts on `SelectedItem` only (WinForms parity).
- Commands (log in a LogCtx scope with `CommandName`):
  - `RefreshCommand`.
  - `OpenFileCommand` — enabled when `SelectedItem?.Exists`; file gone meanwhile → warning "File not found:\n{path}" ("File Not Found"); exception → error "Failed to open file:\n{message}". Also run on row double-tap.
  - `ShowInExplorerCommand` — enabled with a selection; directory missing → warning "Directory not found:\n{dir}" ("Directory Not Found"); exception → error "Failed to show in Explorer:\n{message}".
  - `CopyPathCommand` — enabled with a selection; exception → error "Failed to copy path:\n{message}".
  - `RemoveCommand` — enabled with a selection; `RemoveFile(path)` + refresh; exception → error "Failed to remove file from list:\n{message}".
- `AddDroppedFiles(IEnumerable<string> paths)`: existing files only; type from the extension; size via `GetLength`; `sourceFolders` = the selected profile's `FolderPaths` (empty when no profile is selected); one batch; refresh if at least one was added. Fixes the WinForms bug that always passed an empty list.
- `GetDragPaths(IEnumerable<RecentFileItemViewModel> selected) : IReadOnlyList<string>` — rows with `Exists`.
- Row text: `SizeText` `"{bytes/1024.0:0.0} KB"` and `GeneratedText` `yyyy-MM-dd HH:mm` from `GeneratedAt.LocalDateTime`, both with `CultureInfo.InvariantCulture` (WinForms used the current culture: `1,5 KB` under hu-HU; deliberate difference); `TypeText` = `FileType`, or the mapped type when `Unknown`; `DisplayType` = the same mapped type (colour).
- Sorting: DataGrid columns sort by `SortMemberPath` on raw values (`FileName`, `TypeText`, `SizeBytes`, `GeneratedAt`, `Project`).

### 3.5 View (`RecentFilesView`)

Avalonia 11.3.10 marks `DataObject`, `IDataObject`, `DataFormats.Files` and `DragDrop.DoDragDrop(..., IDataObject, ...)` obsolete; the view uses the replacements.

- **Drag out:** when the grid selection changes, resolve `IStorageFile` for `GetDragPaths(selection)` via `StorageProvider.TryGetFileFromPathAsync(string)` and cache them (cache dropped on refresh). On pointer-move past the drag threshold with the left button pressed on a selected row: set `IsDragging`, build a `DataTransfer` with `DataTransferItem.CreateFile(file)` per cached file, call `DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Copy)` with nothing awaited before it; clear `IsDragging` when it completes. Phase 3 starts with a spike of exactly this (drag one `.md` into Explorer and into a browser chat); fallback if Explorer or the browser refuses it: the obsolete `DataObject` + `DataFormats.Files` API (still present, only CS0618 warnings).
- **Drop in:** `DragDrop.AllowDrop`; `DragOver` accepts (Copy) when `e.DataTransfer.TryGetFiles()` is non-empty; `Drop` passes `TryGetLocalPath()` of each item to `AddDroppedFiles`.
- **Rows:** `LoadingRow` sets `Classes.missing` from `Exists` (grey + italic style); foreground from `DisplayType` via `FileTypeBrushConverter`.
- **Double-tap** runs `OpenFileCommand` only when the source is inside a `DataGridRow` (not a header or empty space).
- **Right-click** on a row selects that row first (as the WinForms ListView), then opens the context menu.

## 4. Edge Cases & Risks

- **Old JSON:** `vectorStoreFolders.json` without `WatchedFolders` → empty list; `"WatchedFolders": null` → empty list (setter).
- **WinForms shares both files:** WinForms keeps `WatchedFolders` (same class) but its `App.config` has `recentFilesMaxCount` 30, so a WinForms save trims `recentFiles.json` to 30 entries. Accepted (WinForms is frozen); written in the user guide.
- **Concurrent writers in one process:** scan and watcher batches are serialized by the worker; handlers on the UI thread may save at the same time; `RecentFilesManager.Save` serializes + writes under `_ioGate`, so the last save always holds the newest list (R1).
- **Two apps writing `recentFiles.json` at once:** last writer wins (existing behaviour, unchanged).
- **Scan cost:** at most `MaxCount` files per scan, one save per scan, excluded folders not entered. Watching a whole repo root with `*.md` can still fill the 200 entries and push exports out; the user guide recommends specific folders (e.g. `.doc`).
- **Timestamps:** max(creation, last write), so a copied or downloaded file (old mtime, new creation time) counts as new; a scan does not make old files look new.
- **Export into a watched folder:** the handler registers it, the watcher re-registers it ~500 ms later keeping type and source folders (union with the root); its time becomes the file timestamp.
- **Project ambiguity:** two profiles matching by source folders → the first by name; documented. Export by profile Z into a folder watched by profile A → Z (pass 1).
- **File still being written:** debounce covers normal saves; if `GetLength` fails, size 0 is stored and the next event corrects it; continuous writers flush every 5 s.
- **Watcher buffer overflow / network folders:** logged; lost events are caught at the next change or the next start. `Watch` and `DirectoryExists` run on the worker, never on the UI thread.
- **Missing watched folder:** skipped and logged; added (and scanned) at the next `ProfilesChanged` after it exists, or at the next start.
- **Threading:** watcher events and scans run off the UI thread; `Items` and `AllProfiles` are only touched on the UI thread (`IUiDispatcher`, snapshots).
- **Selection vs refresh:** refreshes are coalesced, deferred while dragging, and restore the selection, so watcher activity does not break a drag.
- **Disposal:** `WatchedFolderService` and `FileSystemFolderWatcher` are disposed with the provider on exit; `Watch` stops old watchers first, so no watcher leaks on profile changes. Singletons subscribe once.
- **Clipboard without a window:** `CopyTextAsync` logs and does nothing.
- **Drag out API:** proven only by the Phase 3 spike and the manual check; fallback named in §3.5.
- **New package:** `Avalonia.Controls.DataGrid` must match Avalonia 11.3.10; restore needs network.

## 5. Verification Strategy

Plain NUnit 4 + Shouldly + NSubstitute (no Example Mapping, 14a). `VecTool.Studio.Tests` for the ViewModels, `UnitTests` for `Configuration` and `RecentFiles`. Tests use fakes for `IWatchedFileSystem`, `IFolderWatcher`, `IUiDispatcher` (synchronous), and a fixed `TimeProvider`; `RecentFilesConfig` via its explicit constructor; `WatchedFileFilter` via its constructor. Test names are grouped by rule.

| Rule | Tests (input → expected) |
|---|---|
| Profile.WatchedFolders | JSON round trip keeps the list; JSON without the property → empty; JSON `null` → empty; `Clone` copies the list (other instance) |
| Profile.AddWatchedFolder | picked folder → added (normalized) + saved + `ProfilesChanged`; cancel → nothing; duplicate (other case or trailing separator) → nothing saved; no profile → warning; save throws → rolled back + error, no `ProfilesChanged` |
| Profile.RemoveWatchedFolder | selected → removed + saved + `ProfilesChanged`; save throws → restored + error; no selection → command disabled |
| Profile.ProfilesChanged | create profile / remove profile / add exported folder → raised; failed save → not raised |
| Profile.SwitchProfile | switch → that profile's watched folders, selection cleared; no profile → empty |
| Path.Util | `C:\a\b\` and `c:\A\B` normalize equal; `C:\a\bc` not under `C:\a\b`; drive root `C:\` under-check works; UNC `\\server\share\x` under `\\server\share`; relative, empty, invalid → `null` / no match |
| Project.Resolve | source folder = `FolderPaths` → that profile; source folder under a watched folder → profile; empty source folders, file under a watched folder → profile; two profiles matching by source folders → first by name; export by `Z` (source = `Z`'s folder) into `A`'s watched folder → `Z`; same file, empty source folders → `A`; file under an exported folder only → `null`; no match → `null` |
| Watch.Filter | `x.md`, `X.MD`, `a.xml` → match; `a.txt` → no; `~$x.md`, `a.md.tmp`, `.~lock.md` → no; patterns `*.txt` → `a.txt` match; null/empty → defaults |
| Watch.Folders | `Start` → `Watch` gets the union of all profiles' watched folders, distinct, existing only; `ProfilesChanged` → `Watch` with the new union; two quick changes → last union wins |
| Watch.Scan | file inside the retention window → registered with its timestamp; older → skipped; retention 0 → not skipped by age; listed with same or newer time → skipped; more than `MaxCount` candidates → newest `MaxCount`, one batch (one save); list full → candidates older than its oldest entry skipped; excluded folder (`bin`, `.git`) not entered; folder throws → logged, next folder scanned; `ProfilesChanged` with a new folder → only that folder scanned; folder removed mid-scan → nothing registered after removal; `Dispose` cancels the scan; one `FilesRegistered` per scan with registrations, none without |
| Watch.Register | matching new file → batch with root as source folder, type from extension, size, timestamp; existing `Repomix_Xml` entry → type kept, source folders = old ∪ root; non-matching, excluded-segment or missing file → not registered, no event; one file throws → others registered; nested watched folders → longest root |
| Watch.Time | old last-write time, fresh creation time → registered with the creation time |
| Manager.Concurrency | two threads registering 50 files each → no exception, the saved JSON holds all 100 (with `MaxCount` ≥ 100); `RegisterGeneratedFiles` with 3 entries → one store write, policies enforced once |
| Watcher.Debounce (integration, temp folder) | 3 quick file writes → one batch with 3 distinct paths; rename → new path in the batch; continuous writes → a batch by the max wait; `Watch` with a new set → no events from the old folder; `Dispose` → no more events |
| List.Filter | text filter case-insensitive on file name; project filter keeps that project's rows; `null` filter → all; both combine; `StatusText` = row count; profile named "All" is a normal entry |
| List.ProjectFilters | `null` + profile names; selected profile removed → back to `null` |
| List.Refresh | `IsBusy` true → false → one refresh; other property changes → none; `FilesRegistered` → refresh posted via `IUiDispatcher`; two quick requests → one rebuild; refresh keeps the selected paths; refresh while `IsDragging` → deferred until it ends |
| List.Commands | Open: missing file → warning, no shell call; exists → `OpenFile`; shell throws → error. ShowInExplorer: directory missing → warning; else shell call. CopyPath → `CopyTextAsync(path)`. Remove → `RemoveFile(path)` + refresh. CanExecute false without selection (Open also false for a missing file) |
| List.Drop | existing files registered with the selected profile's folders, one batch, one refresh; no profile → empty source folders; non-existing paths ignored; nothing added → no refresh |
| List.DragPaths | only rows with `Exists` |
| List.Row | 1536 bytes → `1.5 KB` under `hu-HU` and `en-US`; date text from a local `DateTimeOffset`, independent of culture; `Unknown` type mapped from extension in `TypeText` and `DisplayType` |

**Guided manual check** (closes Phase 3; Claude cannot drive Avalonia drag and drop or Explorer):
- Proves: the tab is first and shows the real list; columns sort by value; double-click opens; right-click on an unselected row acts on that row; context menu commands; drag out into Explorer and into a browser chat window; drop in; refresh after an action; a watched folder picks up a new and an edited `.md` file within ~1 s with the right project; a file written while Studio is closed appears after the next start; `bin\x.md` in the watched folder does not appear; the project filter.
- Test data: back up `%APPDATA%\VecTool\vectorStoreFolders.json` and `%APPDATA%\VecTool\Generated\recentFiles.json` (copies named `*.s4-backup`, user approval); scratch watched folder `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched\` (Generated folder, per the manual-check rule); test profile `vt-s4-check` holds the watched folder.
- Expected: new `note.md` in the watched folder → row "note.md", Project `vt-s4-check`; `x.txt` → no row; the Studio log shows the registration.
- Restore: delete the test profile in the app; restore the two backups if anything else changed; delete the scratch folder only with the user's approval.

## 6. Diagrams

```plantuml
@startuml
title S4 components
package "VecTool.Studio (view + services)" {
  [RecentFilesView] as V
  [FileSystemFolderWatcher] as FW
  [WatchedFileSystem] as FS
  [AvaloniaFileShellService] as SH
  [AvaloniaUiDispatcher] as UD
}
package "VecTool.Studio.ViewModels" {
  [RecentFilesViewModel] as RVM
  [WatchedFolderService] as WS
  [FolderProfileViewModel] as FP
  [ProjectResolver + PathUtil] as PR
  [WatchedFileFilter] as WF
  [ShellState] as SS
}
package "Libraries" {
  [IRecentFilesManager] as RM
  database "vectorStoreFolders.json\n(WatchedFolders)" as J
}
V --> RVM : bindings, drop, drag paths
RVM --> RM : read, remove, batch drop
RVM --> PR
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
FP --> J : save via IProfileStore
@enduml
```

```plantuml
@startuml
title Watched folder flows (serial worker)
participant "FolderProfileViewModel" as P
participant "WatchedFolderService" as S
participant "FileSystemFolderWatcher" as W
participant "IRecentFilesManager" as M
participant "RecentFilesViewModel" as R
participant "IUiDispatcher" as D
alt Start or ProfilesChanged
  P -> S : snapshot (UI thread)
  S -> W : Watch(union)
  S -> S : scan new folders (cancellable)
  S -> M : RegisterGeneratedFiles(batch, max MaxCount)
else FilesChanged
  W -> S : FilesChanged(paths)
  note right of W : 500 ms debounce, 5 s max wait
  S -> S : filter, exists, root, keep type of listed entries
  S -> M : RegisterGeneratedFiles(batch)
end
S -> R : FilesRegistered
R -> D : Post(refresh)
D -> R : rebuild on UI thread (coalesced, keeps selection)
@enduml
```

## 7. Changes after the manual check (2026-12-16)

Findings of `manual-check.md` (M1–M3) and the user's requests (R-a–R-c), agreed in chat:

- **M1 + R-a, project filter options.** `ProjectFilters` becomes `ObservableCollection<ProjectFilterOption>`; `sealed record ProjectFilterOption(string? Name, string Display)` with `ProjectFilterOption.All` (`Name` null, `Display` "All projects"), `ToString()` → `Display`. `SelectedProjectFilter : ProjectFilterOption` (never null for the view; a null set by the `ComboBox` while its items are replaced counts as All). Options = All + the distinct non-null `Project` values of the current rows (not all profiles), ordered ignoring case; rebuilt on every rebuild of the rows, the collection is replaced only when the names change; the selection is kept by name, else All. A profile named "All projects" is no longer confused with the All option.
- **M2, drop while filtered.** The view's root panel and the grid get `Background="Transparent"` so the empty area under the rows is hit-testable (the drop cursor was "no entry" with fewer rows). After a drop, the rebuild counts the dropped paths that are not in `Items`; when > 0, `StatusText` = `"{Items.Count} of {all rows} files shown ({n} added, hidden by the filter)"` (M4, re-check) until the filters change or the next rebuild.
- **M3, command log.** Each command and the drop log one Info line on success (`Opened '{Path}'`, `Showed '{Path}' in Explorer`, `Copied path '{Path}'`, `Removed '{Path}' from the list`, `Added {Count} dropped files`), inside the existing `CommandName` scope.
- **M5, worker log scope.** `WatchedFolderService.Enqueue` queues the worker continuation under `ExecutionContext.SuppressFlow()`, so a command's LogCtx scope (`AsyncLocal`) does not show up on worker log lines. Test (Watch.Worker): an `AsyncLocal` set by the caller is null inside the worker.
- **R-b, filter clear button.** The filter `TextBox` gets the Fluent `clearButton` class.
- **R-c, environment variables in watched folders.** `PathUtil.TryNormalize` expands environment variables first (`Environment.ExpandEnvironmentVariables`), so every reader (watcher, scan, project resolution, duplicate check) works on `%APPDATA%\...` entries. `PathUtil.ContractKnownFolders(path, variables)` replaces the longest matching value of `LOCALAPPDATA`, `APPDATA`, `USERPROFILE` at a segment boundary with `%NAME%` (case-insensitive, original case of the rest kept); an overload reads the process environment. `AddWatchedFolder` stores and shows the contracted form; the duplicate check compares expanded, normalized paths. Source folders (`FolderPaths`) are unchanged. WinForms does not read `WatchedFolders`.

Tests (plain NUnit, rule names as §5): Path.Util (expand on normalize; contract: under `APPDATA` → `%APPDATA%\x`; under `LOCALAPPDATA` → `%LOCALAPPDATA%` not `%USERPROFILE%\AppData\Local`; `C:\Users\zztx` not contracted by `C:\Users\zzt`; outside → unchanged; equal to the value → `%APPDATA%`), Profile.AddWatchedFolder (stored contracted; duplicate of the expanded form → nothing saved), List.ProjectFilters (options from rows; All first; selection kept by name, else All; a profile named "All projects" is a separate option; null set → All), List.Drop (hidden by filter → status text; visible → plain status; filter change → plain status), List.Commands (Info log line is not asserted; logging is not tested).

