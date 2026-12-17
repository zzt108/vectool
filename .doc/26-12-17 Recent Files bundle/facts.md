# Facts — D. Recent Files rows off the UI thread

## Requirement

Backlog (S4 review F3): "`RecentFilesViewModel.Rebuild` calls `FileExists` per row (up to 200) and `ProjectResolver`,
which normalizes both paths on every comparison; an unreachable network path can freeze the UI. Build rows off the
UI thread and post the result; normalize profile roots once per rebuild."

## Limits and decisions already made

- MVVM: `VecTool.Studio.ViewModels` is UI-agnostic (no Avalonia types); the UI thread is reached only through the
  seam `IUiDispatcher { void Post(Action action); }`. Studio impl: `Dispatcher.UIThread.Post`.
- Tests: NUnit 4 + Shouldly + NSubstitute. `FakeUiDispatcher` (`VecTool.Studio.Tests/Fakes`) runs posted actions
  immediately by default (`Immediate = true`) or queues them (`RunAll()`). Existing tests expect rows right after
  the constructor (`Rebuild()` is synchronous today).
- Max 200 rows (recent-files retention).

## Code today

`VecTool.Studio.ViewModels/RecentFiles/RecentFilesViewModel.cs`
- :62 constructor calls `Rebuild()` synchronously.
- :106-112 `RequestRefresh()` — safe from any thread; merges requests with `Interlocked` and `_dispatcher.Post(RunPendingRefresh)`.
  Callers: `WatchedFolderService.FilesRegistered` (any thread), `ShellState` / profile changes, Refresh button, drops.
- :91-103 `IsDragging` — while a drag runs, refreshes are deferred (`_refreshDeferred`), then `Rebuild()` on drag end.
- :330-340 `RunPendingRefresh` (UI thread).
- :342-361 `Rebuild()`:
  ```csharp
  _rows = _manager.GetRecentFiles()
      .Select(file => new RecentFileItemViewModel(file,
          ProjectResolver.Resolve(file, _profiles.AllProfiles),
          _files.FileExists(file.FilePath)))
      .ToList();
  RebuildProjectFilters(); ApplyFilters();
  ```
- :363-391 `ApplyFilters()` — fills `Items` (ObservableCollection, UI thread), restores selection by path,
  raises `SelectionRestored` (the view reselects rows).
- `FilterText` / `SelectedProjectFilter` changes call `ApplyFilters()` only (no IO).

`RecentFiles/RecentFilesManager.cs:25-27` — `GetRecentFiles()` takes `lock (_gate)`, returns a snapshot list: thread-safe.

`VecTool.Studio.ViewModels/FolderProfileViewModel.cs:64` — `AllProfiles => _all` (`IReadOnlyDictionary<string, VectorStoreConfig>`),
owned and mutated on the UI thread; `VectorStoreConfig.FolderPaths` / `WatchedFolders` are mutable lists edited by the UI.

`VecTool.Studio.ViewModels/RecentFiles/ProjectResolver.cs` — static `Resolve(file, profiles)`: orders profiles by name,
for each profile tests `PathUtil.IsUnderOrEqual(source, root)` for every source folder × root
(`FolderPaths` + `WatchedFolders`), then a second pass on `file.FilePath` against `WatchedFolders`.
`IsUnderOrEqual` normalizes both paths on every call.

`IWatchedFileSystem.FileExists(path)` — synchronous; on an unreachable UNC / mapped drive it can block for seconds.

The view (`VecTool.Studio/Views/RecentFilesView.axaml.cs`) re-resolves drag storage files on `SelectionRestored`
(`ResolveDragFilesAsync`).
