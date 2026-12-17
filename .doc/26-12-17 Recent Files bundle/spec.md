# Spec — Recent Files bundle

Issue: `001 issue.md`. Facts for the threading decision: `facts.md`.  
Decisions (2026-12-17, user): scope A–E; widths only (no font size); D4 for threading, no critic round;  
widths saved on window close, `File` column not persisted; `BuildOutputPath` dated branch deleted (not fixed).

## 1\. Context & Goal

Five small fixes and one feature on the Studio Recent Files tab:

*   **A.** Column widths survive an app restart.
*   **B.** New context menu command "Open with..." (Windows "Choose an app" dialog).
*   **C.** `RecentFilesOutputManager`: dead dated-folder branch removed, own sanitizer replaced by `OutputNaming.SanitizeFileName`.
*   **D.** The UI thread never waits on a network file system while building the rows (variant D4: local paths stay  
    synchronous, network paths are checked in the background); profile roots are normalized once per rebuild.
*   **E.** Nits: dispose replaced `IStorageFile` lists; await the error dialog when adding dropped files.

## 2\. Affected Files

Modify:

*   `VecTool.Studio.ViewModels/Seams/IWatchedFileSystem.cs` — add `IsNetworkPath`.
*   `VecTool.Studio.ViewModels/RecentFiles/IO/WatchedFileSystem.cs` — implement `IsNetworkPath`.
*   `VecTool.Studio.ViewModels/Seams/IFileShellService.cs` — add `OpenWith`.
*   `VecTool.Studio/Services/AvaloniaFileShellService.cs` — implement `OpenWith`.
*   `VecTool.Studio.ViewModels/RecentFiles/RecentFilesViewModel.cs` — D4 rebuild, `OpenWithCommand`, `AddDroppedFilesAsync`.
*   `VecTool.Studio.ViewModels/RecentFiles/ProjectResolver.cs` — instance with pre-normalized roots; static `Resolve` kept as wrapper.
*   `VecTool.Studio.ViewModels/RecentFiles/PathUtil.cs` — expose the comparison on already-normalized paths.
*   `VecTool.Studio/Views/RecentFilesView.axaml` — `Open with...` menu item; column `x:Name`s not needed (header is the key).
*   `VecTool.Studio/Views/RecentFilesView.axaml.cs` — apply/save widths, dispose storage files, await drop.
*   `VecTool.Studio/Services/ServiceProviderFactory.cs` — register the new seams.
*   `RecentFiles/RecentFilesOutputManager.cs` — drop `when`, use `OutputNaming.SanitizeFileName`.
*   `VecTool.Studio/Services/OutputPathSuggester.cs` — comment only (call unchanged).
*   Tests: `VecTool.Studio.Tests/Fakes/FakeWatchedFileSystem.cs`, `VecTool.Studio.Tests/RecentFilesViewModelTests.cs` (incl. the 7 `AddDroppedFiles` tests → `AddDroppedFilesAsync`),  
    `VecTool.Studio.Tests/MainWindowViewModelTests.cs` (new constructor parameter, `FakeBackgroundRunner`),  
    existing `ProjectResolver` / `PathUtil` tests (unchanged, must stay green), `UnitTests/RecentFiles/RecentFilesOutputManagerTests.cs`.
*   Docs: `.doc/USER_GUIDE.md` (Open with, widths), `ChangeLog.md`, `.doc/plans-issues.md` (remove done items).

Create:

*   `VecTool.Studio.ViewModels/Seams/IBackgroundRunner.cs` — `void Run(Action work)`.
*   `VecTool.Studio/Services/ThreadPoolBackgroundRunner.cs` — `Task.Run` with `ExecutionContext.SuppressFlow` (same reason as `WatchedFolderService.Enqueue`).
*   `VecTool.Studio.ViewModels/Seams/IRecentFilesLayoutStore.cs` — `LoadColumnWidths` / `SaveColumnWidths`.
*   `VecTool.Studio/Services/UiStateLayoutStore.cs` — over `UiStateConfig.Load/Save`.
*   `VecTool.Studio.ViewModels/RecentFiles/ColumnWidthState.cs` — pure mapping (which saved widths apply, what to save).
*   `VecTool.Studio.Tests/Fakes/FakeBackgroundRunner.cs` (immediate or queued, like `FakeUiDispatcher`).
*   Tests: `VecTool.Studio.Tests/ColumnWidthStateTests.cs`, `VecTool.Studio.Tests/WatchedFileSystemNetworkPathTests.cs`,  
    `UnitTests/...UiStateLayoutStore` round trip (where `UiStateConfigJsonTests` lives).

## 3\. Architecture & Data Flow

### D. Rows off the UI thread (D4)

New seam members:

```
bool IWatchedFileSystem.IsNetworkPath(string path);   // UNC (\\server\share, \\?\UNC\...) or a drive whose DriveType is Network; never throws, false on invalid input
public interface IBackgroundRunner { void Run(Action work); }
```

`RecentFilesViewModel` keeps, on the UI thread only:

*   `Dictionary<string, bool> _networkExists` (case-insensitive) — last known existence of network files.
*   `int _networkCheckGeneration` and the `CancellationTokenSource` of the running check.

`Rebuild(bool checkNetwork = true)` (UI thread):

1.  `files = _manager.GetRecentFiles()` (thread-safe snapshot); `resolver = ProjectResolver.Create(_profiles.AllProfiles)` (roots normalized once).
2.  Per file: `IsNetworkPath` → `exists = _networkExists.GetValueOrDefault(path, true)`, path added to `pending`;  
    otherwise `exists = _files.FileExists(path)` (local disk, synchronous as today).
3.  Rows, project filters, `ApplyFilters()` as today.
4.  If `checkNetwork` and `pending` is not empty: cancel the previous check, `generation = ++_networkCheckGeneration`,  
    `_background.Run(() => CheckNetwork(pending, token, generation))`.

`CheckNetwork` (worker thread, touches only `_files` and its own locals):

*   Group `pending` by `Path.GetPathRoot` (`\\server\share` or `Z:\`). Per root: `DirectoryExists(root)` false **and** `FileExists(first file  
    of the root)` false → all its files missing, no more per-file calls (at most two timeouts per dead share). `Directory.Exists` is also  
    false on "access denied", so the first-file probe keeps files of a share with an unlistable root from turning grey.  
    Otherwise `FileExists` per file. Stop when cancelled.
*   The whole method is in try/catch: on an exception log a warning and post nothing (rows stay "assumed present").
*   `_dispatcher.Post(() => ApplyNetworkResults(generation, results))`.

`ApplyNetworkResults` (UI thread): ignore when `generation != _networkCheckGeneration`. Write results into `_networkExists`.  
If any value differs from what the rows showed → `Rebuild(checkNetwork: false)` (no new check: no loop).  
While `IsDragging`: the cache is written at once and `_refreshDeferred` is set; the `Rebuild()` after the drag starts one more check,  
which finds no difference and ends.

`ProjectResolver`: `static ProjectResolver Create(IReadOnlyDictionary<string, VectorStoreConfig> profiles)` normalizes every  
`FolderPaths` / `WatchedFolders` root once (invalid roots dropped); instance `string? Resolve(RecentFileInfo file)` normalizes  
the file's source folders and path once and compares with `PathUtil.IsUnderOrEqualNormalized(child, parent)` (the existing  
prefix check, without normalizing). The static `Resolve(file, profiles)` stays as `Create(profiles).Resolve(file)` so existing  
tests and callers do not change. Same results, same order (by profile name, then the watched-folder pass).

SOLID: the ViewModel still owns no thread or Avalonia type (both reached through seams: DIP); network detection lives in the  
file system seam where the IO lives (SRP).

### A. Column widths

```
public interface IRecentFilesLayoutStore
{
    IReadOnlyDictionary<string, int> LoadColumnWidths();     // matches UiState.RecentFilesColumnWidths (int)
    void SaveColumnWidths(IReadOnlyDictionary<string, int> widths);
}
public static class ColumnWidthState
{
    public const string FillColumn = "File";
    public const double MinWidth = 20;
    // Saved widths that apply to the given headers: known header, not FillColumn, >= MinWidth.
    public static IReadOnlyDictionary<string, int> ToApply(IReadOnlyDictionary<string, int> saved, IEnumerable<string> headers);
    // Widths to save: every header except FillColumn, rounded to whole pixels; non-finite or < MinWidth skipped (tab never shown).
    public static IReadOnlyDictionary<string, int> ToSave(IEnumerable<(string Header, double Width)> columns);
}
```

*   `UiStateLayoutStore`: `Load` = `UiStateConfig.Load().RecentFilesColumnWidths`; `Save` = load, replace `RecentFilesColumnWidths`, save  
    (keeps `RecentFilesFontSize` / `RecentFilesRowHeightScale`). File: `uiState.json` next to `vectorStoreFolders.json`.
*   `RecentFilesView`: on `AttachedToVisualTree`, applies `ToApply(...)` as `new DataGridLength(width)` to the matching columns  
    (header text) and subscribes to the host `Window.Closing`; on `Closing`, saves `ToSave(column header, column.ActualWidth)`.  
    Unsubscribes on detach. The store is resolved from `App.ServiceProvider` like the logger today.

### B. Open with

*   `IFileShellService.OpenWith(string path)`; `AvaloniaFileShellService`: `rundll32.exe shell32.dll,OpenAs_RunDLL <path>`.
*   `RecentFilesViewModel.OpenWithCommand`: `CanExecute = CanOpenFile` (selected row exists); body as `OpenFileAsync`  
    (re-check `FileExists`, warning "File Not Found" if gone, else `_shell.OpenWith`, log). Menu item "Open with..." after "Open file in default app".

### C. Output manager cleanup

*   `BuildOutputPath(string fileName, RecentFileType fileType)`: no `when`; returns the sanitized file name only (doc says so).
*   Sanitize the base name first via `OutputNaming.SanitizeFileName` (null → `ArgumentException`, nothing usable), then append the type suffix.  
    The suffix is never passed through the sanitizer (it keeps its leading `_`).
*   Private `SanitizeFileName` deleted. `EnsureDatedDirectory` / `CleanupOldFiles` unchanged.

### E. Nits

*   F6: `RecentFilesView` disposes the previous `_dragFiles` when it is replaced, a resolved list that turned stale (version check), and  
    the current list on detach. Never while `IsDragging` (the running drag holds the list): dispose after the drag ends.
*   F7: `AddDroppedFiles` → `Task AddDroppedFilesAsync(IEnumerable<string>)`, awaits the error dialog; the view's drop handler awaits it  
    inside a try/catch that logs.

## 4\. Edge Cases & Risks

*   **Network file assumed present until checked:** for 1–2 s (or one share timeout) a missing network file shows in normal colour  
    (accepted by the user). "Open"/"Open with" re-check `FileExists` on the UI thread: a click on an unreachable share can still freeze  
    for one timeout (user-initiated, accepted; out of scope).
*   **Drag of an assumed file:** `TryGetFileFromPathAsync` returns null, the file is skipped (today's behaviour for missing files).
*   **Stale check results:** generation counter drops them; cancellation stops the loop between files (a single blocking `FileExists`  
    cannot be interrupted, it just finishes on the worker).
*   **Cache never shrinks:** `_networkExists` holds at most the paths ever listed (≤ 200 live + removed ones); pruned to the current  
    file set on each rebuild.
*   `**IsNetworkPath**` **itself must not block:** UNC is decided by string shape; mapped drives via `DriveInfo.DriveType` (GetDriveType,  
    no network round trip). Any exception → false (treated as local, today's behaviour).
*   **Thread safety:** the worker reads only the `pending` list it was given and `IWatchedFileSystem` (stateless); all dictionaries are  
    touched on the UI thread.
*   **Widths:** corrupt/missing `uiState.json` → `UiStateConfig.Load` returns defaults; NaN/0/negative/unknown headers ignored; app crash  
    loses the widths of that session (accepted). `File` column stays `*`.
*   **Open with quoting:** `OpenAs_RunDLL` takes the rest of the command line as the path; whether a quoted path with spaces works is  
    checked in the manual check (fallback: unquoted).
*   **Sanitizer change:** `OutputNaming.SanitizeFileName` may differ from the old replace-with-`_` for some names; output names of  
    `OutputPathSuggester` already go through it for profile/branch parts, so a stored name changes only for odd suffixes. No data on disk  
    depends on it (names are generated fresh per export).

## 5\. Verification Strategy — Rules & Examples

Example Mapping: **no** (confirmed by the user, 2026-12-17); plain NUnit tests.

| Area | Test (project) | Example → expected |
| --- | --- | --- |
| D | `RecentFilesViewModelTests` (Studio.Tests) | network file, runner queued → row exists, `FileExists` not called for it; `RunAll` → row shows missing |
| D | same | unreachable share root → all its rows missing, no per-file `FileExists` on that root |
| D | same | local file → `FileExists` called synchronously during rebuild (today's behaviour) |
| D | same | check finished after a newer rebuild started → old results ignored |
| D | same | results equal to what the rows show → no extra rebuild (Items not replaced), no second check |
| D | same | results applied while dragging → cache written, rebuild deferred until drag ends |
| D | same | local + network files in one rebuild → local checked synchronously, network pending |
| D | same | files removed from the list → `_networkExists` pruned to the current set |
| D | same | check cancelled by a newer rebuild → posts nothing |
| D | same | worker throws → warning logged, nothing posted, rows unchanged |
| D | same | share root not listable but first file exists → files not marked missing |
| D | `ProjectResolver` tests (existing) | unchanged and green via the static wrapper; new: invalid root ignored, instance resolve = static resolve |
| D | `WatchedFileSystemNetworkPathTests` | `\\server\share\a.md` → true; `\\?\UNC\server\share\a.md` → true; `C:\a.md` → false; `""`, relative, `\0` → false |
| A | `ColumnWidthStateTests` | saved `{Type:200, File:500, Foo:50, Size:5, Project:0}` + headers → apply only `Type`; save excludes `File`, rounds 120.6 → 121, skips `0`, `NaN` and `< 20` (tab never shown) |
| A | `UiStateLayoutStore` round trip (UnitTests) | save widths keeps an existing `RecentFilesFontSize` |
| B | `RecentFilesViewModelTests` | existing row → `OpenWith(path)` called once; file gone → warning dialog, `OpenWith` not called; no selection → cannot execute |
| C | `RecentFilesOutputManagerTests` | `("a<b", MarkdownExport)` → `a_b` + type suffix, no folder; `("<>", x)` and `(".md", x)` → `ArgumentException` |
| E | `RecentFilesViewModelTests` | save fails, dialog task pending → `AddDroppedFilesAsync` task not completed until the dialog completes |

**Manual check (with the user):** proves what tests cannot — real `DataGrid` widths, the Windows dialog, a real unreachable share.  
Test data: a copy of the recent files list is backed up first; one entry pointing to `\\vt-nonexistent\share\x.md` is added to the  
copy in use. Steps: (1) resize `Type`/`Size`, close, restart → widths kept; (2) "Open with..." on a file whose path has a space →  
"Choose an app" dialog; (3) with the fake UNC entry, the window stays responsive on Refresh and the row turns grey after the timeout.  
Expected log lines from `RecentFilesViewModel`. Restore: put the backed-up recent files list back.

## 6\. Diagrams

```
@startuml
title D4 — rebuild with background network check
participant "UI thread\nRecentFilesViewModel" as VM
participant "IWatchedFileSystem" as FS
participant "IBackgroundRunner\n(worker)" as BG
participant "IUiDispatcher" as D

VM -> VM : Rebuild(checkNetwork: true)
VM -> FS : IsNetworkPath(path) per file
alt local path
  VM -> FS : FileExists(path)
else network path
  VM -> VM : exists = cache ?? true\nadd to pending
end
VM -> VM : rows, filters, ApplyFilters
VM -> BG : Run(CheckNetwork(pending, token, generation))
BG -> FS : DirectoryExists(share root)
BG -> FS : FileExists(file) (reachable roots only)
BG -> D : Post(ApplyNetworkResults)
D -> VM : ApplyNetworkResults(generation, results)
alt stale generation
  VM -> VM : ignore
else changed
  VM -> VM : update cache\nRebuild(checkNetwork: false)
end
@enduml
```

```
@startuml
title A — column widths
actor User
participant RecentFilesView as V
participant ColumnWidthState as S
participant "IRecentFilesLayoutStore\n(UiStateLayoutStore)" as L
database "uiState.json" as J

V -> L : LoadColumnWidths() (attached)
L -> J : UiStateConfig.Load
V -> S : ToApply(saved, headers)
V -> V : set column widths
User -> V : resize columns
User -> V : close window (Closing)
V -> S : ToSave(header, ActualWidth)
V -> L : SaveColumnWidths(widths)
L -> J : Load, replace widths, Save
@enduml
```