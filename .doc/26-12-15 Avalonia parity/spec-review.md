# Spec review (Phase 1b) — Avalonia parity, slice S1

Reviewed: `spec.md` against `001 Avalonia parity.md`, `facts.md`, `roast.md` and the code (master @ 17d63f0). No code or other file was changed.

## 1. Summary & verdict

**Verdict: needs changes** before Phase 2. The architecture (ViewModels project, seams, decorator) is sound. The spec is mostly complete on moved-class callers. But it has 4 major gaps that would surface as build/DI/test failures in Phase 3:

1. `ShellUiSink` ↔ `MainWindowViewModel` ↔ `IHandlerFactory` ↔ `IUserInterface` is a DI cycle.
2. `IHandlerFactory` returns the concrete `MDHandler`, whose `ExportSelectedFoldersAsync` is not virtual: the `Actions.ConvertToMd` examples (handler called with path and config / handler throws) cannot be written with NSubstitute.
3. The `ProgressManager` move is not needed (nothing uses it at runtime in WinForms; `ProgressPanel` is never instantiated), and the spec does not say where the progress total comes from in a real run (no handler sets `TotalWork`).
4. `VectorStoreConfig.SaveAll` swallows errors and does not create the directory, so "profile created" can be reported while nothing was saved.

Verified OK: Configuration can host `LastSelectionService` and `PerVectorStoreSettings` (only `VecTool.Configuration` / `.Helpers` deps, `System.Text.Json`); Core can host `ProgressManager`/`ProgressInfo` (uses `VecTool.Configuration.Helpers`, Core references Configuration); the §2 caller list for the moved classes is complete (grep over `*.cs`: exactly the 4 OaiUI files + 4 test files listed); `MDHandler.ExportSelectedFoldersAsync(string, VectorStoreConfig)` matches (`Handlers/MDHandler.cs:28`); `ConfigurationManager` package reaches Studio transitively (Configuration/Core/Handlers `.csproj`), and an `App.config` in an exe project is copied as `VecTool.Studio.dll.config`; RecentFiles is already compiled into Studio transitively (`ServiceProviderFactory.cs:7` has `using VecTool.RecentFiles`), so the direct reference is only hygiene.

## 2. Findings

| ID | Severity | Location | Finding |
|---|---|---|---|
| R1 | major | spec §3.3, §3.5 | DI cycle. `MainWindowViewModel` needs `IHandlerFactory`; the factory needs `IUserInterface` (`FileHandlerBase.cs:27`, `MDHandler.cs:17`) = `AvaloniaUserInterface`; that forwards to `ShellUiSink`; the sink "updates `MainWindowViewModel`". Constructor injection of singletons cannot resolve this. Fix: the sink owns/updates a small `ShellState` (observable: `StatusText`, `ProgressValue`, `ProgressMaximum`, `IsBusy`) that the VM exposes/wraps, with no back reference to the VM. |
| R2 | major | spec §3.2, §5 `Actions.ConvertToMd` | `IHandlerFactory.CreateMarkdownHandler()` returns concrete `MDHandler`; `ExportSelectedFoldersAsync` is non-virtual (`MDHandler.cs:28`), so NSubstitute cannot intercept it. "handler called with path and current config" and "handler throws" are unwritable. Fix: add a seam, e.g. `IMarkdownExporter { Task ExportAsync(string path, VectorStoreConfig cfg); }` (Studio implementation wraps `MDHandler`), or let `IHandlerFactory` return that. |
| R3 | major | spec §2, §3.3, F4 | `ProgressManager`/`ProgressInfo` move is not needed for S1. `WinFormsUserInterface` does not use it (`OaiUI/WinFormsUserInterface.cs:41-87` uses `TotalWork` directly); `ProgressPanel` is not referenced by any other OaiUI file (grep). The roast's F4 premise ("dropping it regresses progress UX") does not hold for the actual WinForms behavior. The Shell.ProgressAndStatus examples need only `TotalWork`. Dropping the move removes 1 project move, 4 caller edits (`ProgressPanel.cs`, `ProgressManagerTests.cs` ...) and the `ProgressChanged` thread-affinity risk. Move it in the slice that shows ETA, if ever. |
| R4 | major | spec §3.3 | Progress total is undefined for real runs. No handler sets `TotalWork` (grep `Handlers/`: only the interface declares it); WinForms computes it inside `WinFormsUserInterface.WorkStart` via private `GetTotalFolders` (:113). `AvaloniaUserInterface.UpdateProgress` falls back to 100 (`AvaloniaUserInterface.cs:68`). "else from `WorkStart`" is not implementable as written (`WorkStart` gets folder paths, not a count). Specify: `ShellUiSink.WorkStart` computes the total like `GetTotalFolders` (count folders + subfolders; 1 if none), or state that S1 shows an indeterminate/percentage bar. Add an example for it. |
| R5 | major | spec §3.5 / §4 | Save failures are invisible. `SaveAll` catches and logs (`VectorStoreConfig.Persistence.cs:98-101`) and does `File.WriteAllText` without `Directory.CreateDirectory` (:95). With the path moved to `%APPDATA%\VecTool\` a missing folder means create-profile and add-folder show success but persist nothing. Fix: `SaveAll` creates the parent directory; `IProfileStore.SaveAll` returns bool / throws so the VM shows an error. Add an example "save fails → error message, profile not listed as created". |
| R6 | major | spec §3.5 vs §5 vs §4 | Contradiction: `HasFolders` drives `CanExecute` of Convert (disabled), yet the command also has a "no folders → warning" branch and §5 says "command disabled / warning". A disabled menu item can never show the warning, and WinForms parity (`MainForm.MenuActions.cs:17-21`) is the warning. Decide one. Recommended: command enabled unless `IsBusy`; warning when no folders; drop `HasFolders` from `CanExecute` (it may still dim nothing). Fix §4 ("Convert is disabled") accordingly. |
| R7 | major | spec §3.5, `MainWindowViewModel` | Seams cannot express Exit and window title. (a) `ExitCommand` in a net10.0 VM project cannot close the window; `IShellService` has no shutdown member. (b) Window title needs the version (WinForms `UpdateFormTitle`, `MainForm.Core.cs:117-126`), but `IVersionProvider` lives in `VecTool.Studio.Versioning` (Studio project), which the VM project cannot reference. Fix: add `IShellService.Shutdown()` (or `Exit` in code-behind), and either a tiny `IAppInfo { string Version }` seam in ViewModels or build the title in the view from `ProfileTitle` + version. |
| R8 | major | spec §2, §3.2 | Handler construction is under-specified and probably broken today. `MDHandler` needs a non-generic `ILogger` (`MDHandler.cs:17`); `AddLogging` registers only `ILogger<T>` and `ServiceProviderFactory` registers none, so `GetService<MDHandler>()` (`MainWindow.axaml.cs:227`) cannot be resolved by DI as is (inventory claims "works": please confirm by running; I did not). `HandlerFactory` must do `new MDHandler(loggerFactory.CreateLogger<MDHandler>(), ui, recentFiles, traverser)` (4-arg ctor exists, `MDHandler.cs:21`). State this and remove the `MDHandler` transient registration. |
| R9 | minor | spec §2 | Files missing from §2: `IProfileStore` (+ Studio implementation, named in §3.5/§6 only), `FileFilter` record, DI registrations for `ILastSelectionService`, `IProfileStore`, `ShellUiSink`/`ShellState`, `IFileMarkerExtractor` already there. Also `ILogger<>` use in VMs (LogCtx scope `CommandName=ConvertToMarkdown` in §5 manual check requires LogCtx; it flows transitively from Configuration, but say so). |
| R10 | minor | spec §2, §3.4 | Config path claims do not match the code. `OaiUI/App.config` already has `recentFilesOutputPath` = `%AppData%/VecTool/Generated` (literal-expanded today: the stray `%AppData%` folders under repo root and `OaiUI/bin/Debug/net10.0-windows7.0/%AppData%`), so the change is "expand", not "rename". `vectorStoreFoldersPath` is `../../vectorStoreFolders.json` (relative to cwd; resolves to `OaiUI/bin/`). Say which keys change and that `RecentFilesConfig` expands in `FromAppConfig` (before the `GetInvalidPathChars` check, `RecentFilesConfig.cs:34`) and not in the explicit-value constructor. |
| R11 | minor | spec §2 `Config paths`, §5 `Config.ExpandPaths` | Three readers duplicate the same "read key, expand" logic, and `LoadAll`/`SaveAll` read static `ConfigurationManager` (not testable; `UnitTests/App.config` has no `vectorStoreFoldersPath`). Add one helper (e.g. `ConfiguredPath.Resolve(string? raw)` in Configuration, `Environment.ExpandEnvironmentVariables` + trim) used by `LoadAll`, `SaveAll`, `UiStateConfig.InferConfigDirectory` (:174, then `Path.GetDirectoryName`) and `RecentFilesConfig.FromAppConfig`; unit-test the helper and `RecentFilesConfig` via `IAppSettingsReader`. Clarify the explicit `configPath` argument: expand it or not (recommend: not). Add examples: null/empty/whitespace, `%UNKNOWN%\x` unchanged, forward slashes, `%AppData%` vs `%APPDATA%` (case-insensitive on Windows). |
| R12 | minor | spec §5 `Profile.CreateValidates` | Behavior change disguised as parity. WinForms duplicate check is case-sensitive (`ContainsKey` on a default `Dictionary`, `MainForm.VectorStoreManagement.cs:97`) and last-selection match is `Ordinal` (:36). Spec says case-insensitive. Either keep WinForms semantics (ordinal) or state the change; if case-insensitive, `"a"` and `"A"` already in an existing JSON still coexist. Also state list order (WinForms sorts `OrdinalIgnoreCase`, :23) since "first profile" depends on it. |
| R13 | minor | spec §3.5, §4 | Load must not write last selection. In WinForms an empty/invalid selection calls `SetLastSelectedVectorStore(null)` (:73). Studio with a missing/corrupt `vectorStoreFolders.json` (e.g. before the manual copy) would wipe `Civ6AIExport` from the real `%APPDATA%\VecTool\user-settings.json`. Rule: persist last selection only on a user-driven selection change of a valid profile, never during load, never `null`. Add example. |
| R14 | minor | spec §3.5 `ConvertToMarkdownCommand`, §5 | Parity gaps vs `MainForm.MenuActions.cs:22-27`: WinForms suggests a full path under the Generated folder (`RecentFilesOutputManager.BuildOutputPath("{vs}_{branch}", Codebase_Md)`) with a sanitized name; spec suggests only a file name from the profile name, via an interface with no initial folder. State the intended behavior (S1 may drop the branch; say so) and that the name is sanitized (profile names may contain invalid file chars). Also WinForms calls `WorkStart` then `WorkFinish` in `finally`; `MDHandler` also calls both (`MDHandler.cs:~127`): define who owns `IsBusy` (recommend VM sets it, sink only mirrors status/progress; `WorkFinish` must not clear it early). |
| R15 | minor | spec §2/§3.2 | `AvaloniaDialogService` and clipboard need a `TopLevel`/`Window`; the DI singleton is built before the window exists (`App.axaml.cs:65-69`). Specify how it gets the window (e.g. `Func<TopLevel?>` from `IClassicDesktopStyleApplicationLifetime.MainWindow`). `ShowMessageAsync` with no owner → fallback behavior. |
| R16 | minor | spec §2 | Recent files setup is incomplete. OaiUI does `Directory.CreateDirectory(OutputPath)` and `recentFilesManager.Load()` (`MainForm.Core.cs:57-61`); spec §4 mentions the directory only, never `Load()`. Studio DI can do the same (`RecentFilesConfig.FromAppConfig()`, `FileRecentFilesStore`, `RecentFilesManager`, all in already-referenced assemblies). Existing data: the live recent list moves from literal `%AppData%` folders to the real `%APPDATA%\VecTool\Generated\recentFiles.json` (an Oct 2025 file exists there); add to the manual-check preparation, or accept that the list restarts. Also uiState.json (UiStateConfig) lands next to the new `vectorStoreFolders.json`, so WinForms window layout resets once. |
| R17 | minor | spec §3.5 | `FolderProfileViewModel` edge cases without examples: "already listed" folder comparison (ordinal like WinForms vs case-insensitive/trailing slash on Windows); `SelectedProfile` changed to a name no longer in the dictionary; `FolderPaths` null in JSON (`config.FolderPaths ?? ...` in WinForms :79). Add 1 example each or say "ordinal, as WinForms". |
| R18 | minor | spec §3.1, §5 | Test project setup not stated: `VecTool.Studio.Tests` references only ViewModels, which is fine (project references flow transitively, all `net10.0`; `MessageType`/`IUserInterface` from Handlers are reachable). But `ShellUiSinkTests` constructs a sink that touches no Avalonia types only if the sink does not call `Dispatcher`; keep that rule explicit. The `Config.ExpandPaths` row lives in `UnitTests` (net10.0-windows7.0, OK). Add `Microsoft.NET.Test.Sdk`/`NUnit3TestAdapter` (same versions as `UnitTests.csproj`) to the new project. |
| R19 | minor | spec §3.4 | `App.config`: copy `OaiUI/App.config` keys but not `<startup><supportedRuntime ...NETFramework 4.8>` (irrelevant for .NET Core, confusing). The prompts keys (`promptsRepositoryPath = C:\Git\AiPrompts` etc.) are not needed before S5; list which keys Studio needs now (`vectorStoreFoldersPath`, `excludedFiles`, `excludedFolders`, `recentFiles*`). Keeps the "same keys" promise honest without dragging dead config. |
| R20 | minor | spec §1/§3.6 | Scope: S1 includes "real recent files manager" and the full `MessageDialog` Yes/No confirm. Confirm is first used in S2 (overwrite confirm); `IShellService` is "declared in S1 but first used in S4" (YAGNI, except for the Exit member in R7). Consider declaring `ConfirmAsync`/`IShellService` members when first used, keep S1 to `PickFolder`, `PickSaveFile`, `ShowMessage`, `Shutdown`. `PickOpenFileAsync` also first used in S2 (Run Tests). |
| R21 | minor | spec §4 | Smaller edges: `LastSelectionService` constructor calls `Directory.CreateDirectory` outside any try (`LastSelectionService.cs:~22`) so an unwritable `%APPDATA%` kills DI at startup (behavior is "unchanged", but now it is on the Studio startup path: mention or guard). `LastSelectionService` read/write is thread-safe within one instance only (separate instances in two apps and `RecentFilesPanel.DataBinding.cs:109` constructs a new one): accepted, note it. |

## 3. Simpler design (optional)

- Drop the `ProgressManager` move (R3): S1 = `ShellUiSink` + `TotalWork`/folder count. Saves a moved project area and four caller edits.
- One shared path helper (R11) instead of three ad-hoc expansions.
- Declare seam members when first used (R20).

## 4. Proposed spec changes

```diff
 ## 2. Affected Files (S1)
-- `Seams/IDialogService.cs`, `Seams/IShellService.cs`, `Seams/IHandlerFactory.cs`
-- `ShellUiSink.cs` (`IUserInterface` for the ViewModels)
+- `Seams/IDialogService.cs`, `Seams/IShellService.cs` (S1 members: clipboard-free, `Shutdown()`), `Seams/IHandlerFactory.cs`, `Seams/IMarkdownExporter.cs`, `Seams/IProfileStore.cs`, `Seams/IAppInfo.cs` (version string), `FileFilter.cs`
+- `ShellState.cs` (observable status/progress/busy state) and `ShellUiSink.cs` (`IUserInterface`; updates `ShellState`, no reference to any ViewModel)
```

```diff
-- `OaiUI/Progress/ProgressManager.cs`, `OaiUI/Progress/ProgressInfo.cs` (incl. `IProgressReporter`, `IClock`) → `Core/Progress/`
-- Callers to update: `OaiUI/MainForm/MainForm.Core.cs`, `OaiUI/MainForm/MainForm.SettingsTab.cs`, `OaiUI/Progress/ProgressPanel.cs`, `OaiUI/RecentFiles/RecentFilesPanel.DataBinding.cs`, `UnitTests/Configuration/PerVectorStoreSettingsTests.cs`, `UnitTests/Core/LastSelectionServiceTests.cs`, `UnitTests/Services/LastSelectionServiceTests.cs`, `UnitTests/Progress/ProgressManagerTests.cs`.
+- `ProgressManager` stays in OaiUI: neither WinForms nor S1 uses it at runtime (progress bar is driven by `TotalWork`). Revisit when an ETA is shown.
+- New namespaces: `VecTool.Configuration` for `LastSelectionService`/`ILastSelectionService` and `PerVectorStoreSettings`.
+- Callers to update: `OaiUI/MainForm/MainForm.Core.cs`, `OaiUI/MainForm/MainForm.SettingsTab.cs`, `OaiUI/RecentFiles/RecentFilesPanel.DataBinding.cs`, `UnitTests/Configuration/PerVectorStoreSettingsTests.cs`, `UnitTests/Core/LastSelectionServiceTests.cs`, `UnitTests/Services/LastSelectionServiceTests.cs`.
```

```diff
 **Config paths:**
-- `OaiUI/App.config` — `vectorStoreFoldersPath` → `%APPDATA%\VecTool\vectorStoreFolders.json`, `recentFilesOutputPath` → `%APPDATA%\VecTool\Generated`.
-- `Configuration/VectorStoreConfig/VectorStoreConfig.Persistence.cs` (:55-57, :88), `Core/Configuration/UiStateConfig.cs` (:174), `Core/Configuration/RecentFilesConfig.cs` — expand environment variables on the configured path.
+- `OaiUI/App.config` — `vectorStoreFoldersPath` (now `../../vectorStoreFolders.json`) → `%APPDATA%\VecTool\vectorStoreFolders.json`; `recentFilesOutputPath` is already `%AppData%/VecTool/Generated` (only the expansion is new).
+- New `Configuration/ConfiguredPath.cs`: `Resolve(string? raw)` = trim + `Environment.ExpandEnvironmentVariables`. Used by `VectorStoreConfig.Persistence.cs` (:56, :88, config value only, not the explicit `configPath` argument), `UiStateConfig.cs` (:174, before `Path.GetDirectoryName`) and `RecentFilesConfig.FromAppConfig` (before validation).
+- `VectorStoreConfig.SaveAll` creates the parent directory and reports failure (returns `bool`).
```

```diff
 ### 3.3 Handler → UI channel (fix F1)
-- `ShellUiSink` (plain C#) updates `MainWindowViewModel` (`StatusText`, `ProgressValue`, `ProgressMaximum`, `IsBusy`) and feeds `ProgressManager` (moved to Core; total from `TotalWork`, else from `WorkStart`). ...
+- `ShellUiSink` (plain C#) updates `ShellState` (`StatusText`, `ProgressValue`, `ProgressMaximum`); `MainWindowViewModel` exposes it. No reference from the sink to a ViewModel (avoids a DI cycle with `IHandlerFactory`). `ProgressMaximum`: `TotalWork` if > 0, else computed in `WorkStart` as folders + subfolders (1 if none), as `WinFormsUserInterface.GetTotalFolders`. `IsBusy` is owned by the command (set before, reset in `finally`); `WorkFinish` only resets progress and status.
```

```diff
 ### 3.2 Seams (in the ViewModels project)
-    MDHandler CreateMarkdownHandler();
+    // S1: only the Markdown exporter; MDHandler is wrapped, because its methods are not virtual
+    IMarkdownExporter CreateMarkdownExporter();
```

```diff
 - `ConvertToMarkdownCommand` ...: no folders → warning "Please select one or more folders first."; ...
+  Command is enabled unless `IsBusy` (WinForms shows the warning; a disabled item could not). `HasFolders` is not part of `CanExecute`. `HandlerFactory` builds `MDHandler` with `ILoggerFactory.CreateLogger<MDHandler>()`, the shared `IUserInterface`, `IRecentFilesManager`, `IFileSystemTraverser` (non-generic `ILogger` is not in DI); remove the `MDHandler` transient registration.
+- Load never writes `user-settings.json`; only a user selection change of an existing profile does (never `null`).
+- Duplicate check: ordinal like WinForms (decision needed, see review R12).
+- Save failure (`IProfileStore.SaveAll` false) → error message, profile not selected.
```

```diff
-| Actions.ConvertToMd | no folders → command disabled / warning · save picker cancelled → handler not created · path chosen → handler called ... |
+| Actions.ConvertToMd | no folders → warning, picker not shown · save picker cancelled → exporter not created · path chosen → `IMarkdownExporter.ExportAsync(path, CurrentConfig)` called once, info message · exporter throws → error message, `IsBusy` false · second invocation while busy → not executed |
+| Profile.LoadKeepsLast | `LoadAll` empty or throws → `SetLastSelectedVectorStore` never called · last = B but B missing → A selected, last selection not overwritten at load |
+| Profile.SaveFails | `SaveAll` returns false on create → error message, name box kept · on add folder → error message |
+| Shell.TotalFallback | `TotalWork=0`, `WorkStart` with 2 folders (3 subfolders each) → `ProgressMaximum` 8 · no folders → 1 |
+| Config.ResolvePath | null/""/"  " → null/unchanged per helper contract · `%APPDATA%\VecTool\x.json` and `%AppData%/VecTool/x.json` → same absolute path · `%NOPE%\x` unchanged · plain absolute path unchanged · `RecentFilesConfig.FromAppConfig` with `%APPDATA%\VecTool\Generated` → expanded `OutputPath` and `StorageFilePath` |
```

```diff
 - **Data already on disk:** ...
+  Also: today's live recent list sits under literal `%AppData%` folders (repo root and `OaiUI/bin/Debug/net10.0-windows7.0/`); after S1 both apps read `%APPDATA%\VecTool\Generated\recentFiles.json` (an Oct 2025 file exists), so the list restarts unless copied in the manual check preparation. `uiState.json` moves next to the new `vectorStoreFolders.json` (WinForms layout resets once). Delete both stray `%AppData%` folders (user's call).
```

## 5. Items to decide (for the user)

1. R12: keep WinForms' case-sensitive duplicate check, or make it case-insensitive (behavior change)?
2. R6: Convert enabled with a warning (WinForms parity) or disabled without folders?
3. R3: drop the `ProgressManager` move from S1 (recommended)?
4. R14: should the suggested save path include the Generated folder and branch name, or only a file name?
