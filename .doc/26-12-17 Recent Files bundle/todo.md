# Todo — Recent Files bundle

Spec: [spec.md](spec.md) (reviewed in [spec-review.md](spec-review.md), all findings applied). Phase 2 planned 2026-12-17. Branch `feature/recent-files-bundle`.

Tests: plain NUnit 4 + Shouldly + NSubstitute (no Example Mapping, user decision 2026-12-17). Studio tests in `VecTool.Studio.Tests`, the rest in `UnitTests`.

## C. Output manager cleanup

- [ ] **1. `BuildOutputPath` without `when`, own sanitizer removed.** `RecentFiles/RecentFilesOutputManager.cs`: drop the `when` parameter and the dead `datedDir`; sanitize the base name via `OutputNaming.SanitizeFileName` (null → `ArgumentException`), then append the type suffix; delete the private `SanitizeFileName`. Fix the comment in `VecTool.Studio/Services/OutputPathSuggester.cs`. Tests in `UnitTests/RecentFiles/RecentFilesOutputManagerTests.cs`: `("a<b", MarkdownExport)` → `a_b` + suffix, no folder; `("<>", x)` and `(".md", x)` → `ArgumentException`.
  - Verification: `dotnet test UnitTests/UnitTests.csproj` green, new tests pass.

## E. Nit F7 (view model part)

- [ ] **2. `AddDroppedFilesAsync`.** `RecentFilesViewModel.AddDroppedFiles` → `Task AddDroppedFilesAsync(IEnumerable<string>)`, awaits the error dialog. Move the 7 existing tests (`RecentFilesViewModelTests.cs:462-534`) to the async name; new test: save fails, dialog task pending → the returned task is not completed until the dialog completes. The view's drop handler (`RecentFilesView.axaml.cs`) becomes `async void` with try/catch that logs.
  - Verification: `dotnet test VecTool.Studio.Tests` green, new test passes.

## D. Rows off the UI thread

- [ ] **3. `IWatchedFileSystem.IsNetworkPath`.** Add to the seam, implement in `WatchedFileSystem` (UNC / `\\?\UNC\` by string shape, mapped drive via `DriveInfo.DriveType`, any exception → false), implement in `FakeWatchedFileSystem` (a settable set of network paths). Tests `WatchedFileSystemNetworkPathTests`: `\\server\share\a.md` → true; `\\?\UNC\server\share\a.md` → true; `C:\a.md` → false; `""`, relative, `\0` → false.
  - Verification: new tests pass, suite green.

- [ ] **4. `ProjectResolver` instance with pre-normalized roots.** `PathUtil.IsUnderOrEqualNormalized(child, parent)`; `ProjectResolver.Create(profiles)` + instance `Resolve(file)`; static `Resolve(file, profiles)` stays as a wrapper. New tests: invalid root ignored; instance result = static result. Existing `ProjectResolverTests` / `PathUtilTests` unchanged and green.
  - Verification: `ProjectResolverTests`, `PathUtilTests` green.

- [ ] **5. `IBackgroundRunner` + wiring (no behaviour change yet).** Seam `IBackgroundRunner.Run(Action)`, `ThreadPoolBackgroundRunner` (`Task.Run` with `ExecutionContext.SuppressFlow`), `FakeBackgroundRunner` (immediate or queued), DI registration in `ServiceProviderFactory`, new constructor parameter of `RecentFilesViewModel` (unused so far); update `RecentFilesViewModelTests` setup and `MainWindowViewModelTests.cs:49`.
  - Verification: build green, all `VecTool.Studio.Tests` green.

- [ ] **6. `Rebuild(checkNetwork)` with the network cache.** Local path → `FileExists` synchronously; network path → `_networkExists` (default true), collected in `pending`; resolver created once per rebuild; cache pruned to the current file set. No background check yet. Tests: network file → row exists, `FileExists` not called for it; local file → `FileExists` called synchronously; mixed local + network; cache pruned.
  - Verification: new tests pass, existing `RecentFilesViewModelTests` green.

- [ ] **7. Background check + `ApplyNetworkResults`.** `CheckNetwork` (group by root, root + first-file probe, cancellation, try/catch with warning), generation counter, `CancellationTokenSource`, `ApplyNetworkResults` (stale ignored, rebuild only on difference with `checkNetwork: false`, drag deferral via `_refreshDeferred`). Tests (spec §5, area D): queued runner → `RunAll` turns the row missing; unreachable root → all missing, no per-file `FileExists` after the probe; unlistable root but first file exists → not missing; stale generation ignored; equal results → no rebuild and no second check; results while dragging → cache written, rebuild deferred; cancelled check posts nothing; worker throws → warning, nothing posted.
  - Verification: the new tests pass, suite green.

## B. Open with

- [ ] **8. `OpenWith` command.** `IFileShellService.OpenWith`, `AvaloniaFileShellService` (`rundll32.exe shell32.dll,OpenAs_RunDLL <path>`), `RecentFilesViewModel.OpenWithCommand` (`CanExecute = CanOpenFile`, notified by `SelectedItem`), menu item "Open with..." after "Open file in default app" in `RecentFilesView.axaml`. Tests: existing row → `OpenWith(path)` once; file gone → warning dialog, `OpenWith` not called; no selection → cannot execute.
  - Verification: new tests pass, suite green, app builds.

## A. Column widths

- [ ] **9. `ColumnWidthState`.** Pure class per spec §3 A (`FillColumn`, `MinWidth`, `ToApply`, `ToSave`), int dictionaries. Tests `ColumnWidthStateTests`: saved `{Type:200, File:500, Foo:50, Size:5, Project:0}` → apply only `Type`; save excludes `File`, rounds 120.6 → 121, skips `0`, `NaN`, `< 20`.
  - Verification: new tests pass.

- [ ] **10. `IRecentFilesLayoutStore` + `UiStateLayoutStore`.** Seam in ViewModels, implementation over `UiStateConfig.Load/Save` (keeps `RecentFilesFontSize` / `RecentFilesRowHeightScale`), DI registration. Round-trip test in `UnitTests` next to `UiStateConfigJsonTests`: saving widths keeps an existing `RecentFilesFontSize`.
  - Verification: new test passes, suite green.

- [ ] **11. `RecentFilesView` applies and saves widths.** On `AttachedToVisualTree`: apply `ToApply(...)` to the columns by header, subscribe to the host `Window.Closing`; on `Closing`: save `ToSave(header, ActualWidth)`; unsubscribe on detach. Store resolved from `App.ServiceProvider`.
  - Verification: app builds; behaviour proven in the manual check (task 14).

## E. Nit F6 (view part)

- [ ] **12. Dispose `IStorageFile` lists.** `RecentFilesView`: dispose the previous `_dragFiles` when replaced, a stale resolved list, and the current list on detach; never while `IsDragging` (after the drag ends).
  - Verification: app builds; no regression in drag in the manual check.

## Docs

- [ ] **13. Docs.** `.doc/USER_GUIDE.md` (Open with..., widths are remembered), `ChangeLog.md`, `.doc/plans-issues.md` (remove the done items: widths, open with, `BuildOutputPath`; keep the font-size part of the widths issue as its own open entry).
  - Verification: the items are gone from Open, a font-size entry remains.

## Manual check

- [ ] **14. Guided manual check (manual, with the user).** Per spec §5: back up the recent files list, add `\\vt-nonexistent\share\x.md` to the copy in use. (1) Resize `Type`/`Size`, close, restart → widths kept. (2) "Open with..." on a file whose path has a space → "Choose an app" dialog (quoted vs unquoted path is decided here). (3) Fake UNC entry: window stays responsive on Refresh, the row turns grey after the timeout.
  - Verification: `manual-check.md` outcome plus the expected `RecentFilesViewModel` log lines; then restore the backed-up list.
