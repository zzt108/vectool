# Roast — where the UI orchestration lives in VecTool.Studio

Facts: `facts.md`. Sketches A–E were offered; the user picked **C** only for the critic round (2026-12-15).

## Sketches not sent to critics

- **A — code-behind port** (simplest): partial `MainWindow` files per area calling handlers and `StorageProvider` directly. Not picked: barely testable without a UI.
- **B — MVVM Toolkit, ViewModels inside VecTool.Studio**: not picked; C is B with a compile-time wall between UI and logic.
- **D — ReactiveUI**: not picked; learning curve spreads through the whole code for a one-person project.
- **E — hand-rolled MVVM**: not picked; B/C with boilerplate written by hand.

## C — ViewModels in a separate Avalonia-free project

New `VecTool.Studio.ViewModels` (net10.0, CommunityToolkit.Mvvm), ViewModels per area (`MainWindowViewModel`, `FolderProfileViewModel`, `SettingsViewModel`, `RecentFilesViewModel`, `PromptsViewModel`), UI seams `IDialogService` + `IShellService` implemented in VecTool.Studio, compiled bindings, tests in new `VecTool.Studio.Tests` referencing only the ViewModels project.

### Critic round 1

Verified: Handlers, Core, Configuration, RecentFiles target `net10.0` — a net10.0 VM project can reference them. `LastSelectionService` and `PerVectorStoreSettings` have nothing Windows-only.

| # | Severity | Flaw | Outcome |
|---|---|---|---|
| 1 | serious | Proposed `IUiDispatcher` double-marshals: `AvaloniaUserInterface` already Posts every call (`VecTool.Studio/Services/AvaloniaUserInterface.cs:38,51,59,77,98`) | fixed (F1) |
| 2 | serious | Handlers need per-call args: `GitRunner(workingDirectory)` (`GitRunner.Core.cs:18`), `GitChangesHandler(rootPath)` (`GitChangesHandler.cs:25`), `HandoffPackBuilder(IGitRunner, IRepomixRunner)`; `FileSizeSummaryHandler` news its own traverser (`FileSizeSummaryHandler.cs:32`) | fixed (F2) |
| 3 | serious | Studio uses `NoopRecentFilesManager` (`ServiceProviderFactory.cs:98`) | fixed (F3) |
| 4 | serious | `ProgressManager` has ETA/snapshot logic (`ProgressManager.cs:105`); dropping it regresses progress UX | fixed (F4) |
| 5 | minor | `IUserInterface` has no confirm/picker; overwrite confirm (`MainForm.MenuActions.cs:94`) belongs in the VM via `IDialogService` | accepted, by design |
| 6 | minor | A third test project to maintain | accepted: `UnitTests` goes away with OaiUI |
| 7 | minor | Heavy for S1; `MainWindow.axaml.cs` must leave `x:CompileBindings="False"` | accepted: S1 builds only skeleton + `MainWindowViewModel` + `FolderProfileViewModel` |
| 8 | minor | Clipboard needs `TopLevel` | accepted: `IShellService` implemented in VecTool.Studio |

### Fixes

- **F1:** VM project has `ShellUiSink : IUserInterface` (plain C#, updates `MainWindowViewModel`). `AvaloniaUserInterface` becomes a decorator: Post once to the UI thread, then forward to `ShellUiSink`. No `IUiDispatcher`.
- **F2:** `IHandlerFactory` in the VM project, one Create method per handler with its per-call args; implemented in Studio, mocked in tests.
- **F3:** S1 registers the real recent files manager (as OaiUI does, `MainForm.Core.cs:57-61`); Recent Files tab UI stays in S4.
- **F4:** `ProgressManager`, `ProgressInfo`, `IProgressReporter`, `IClock` move unchanged into Core; `ShellUiSink` uses them.

### Fix check

All four hold. Caveats, to carry into spec.md:
- F1: the decorator must forward `TotalWork` too (`Handlers/IUserInterface.cs:12`).
- F2/F4: `IUserInterface` carries no total for `ProgressManager.Start`: take it from `TotalWork` / `WorkStart`.
- F3: Studio gets RecentFiles transitively via Handlers (`Handlers.csproj:21`); add a direct reference anyway. `RecentFilesConfig.FromAppConfig()` falls back to a working-directory-relative `Generated` folder (`RecentFilesConfig.cs:17,50-59`) and Studio has no App.config: give it an absolute path. Studio and OaiUI may share `recentFiles.json`.
- F4: moving breaks namespace `oaiUI.Progress` in `ProgressPanel.cs` and `UnitTests/Progress/ProgressManagerTests.cs`: update the usings. `ProgressChanged` fires on the caller's thread, so `ShellUiSink` is only safe behind the F1 Post.

## Result

C survives with fixes F1–F4. Chosen by the user.
