# Spec — Avalonia parity, slice S2 (actions)

Parent: `.doc/26-12-15 Avalonia parity/spec.md` (architecture, seams, layers; S2 outline in §3.6). Decisions agreed 2026-12-15: B (`ActionsViewModel` + `ActionRunner`), A (one seam per action), no Example Mapping, no extra install dialog.

## 1. Context & Goal

Add the seven remaining WinForms actions to `VecTool.Studio` with the same behaviour as `OaiUI/MainForm/MainForm.MenuActions.cs`:

| Action | WinForms handler | Output type |
|---|---|---|
| Get Git Changes (git diff + MD export, in parallel) | `GitChangesHandler` + `MDHandler` | `Git_Md` + `Codebase_Md` |
| File Size Summary | `FileSizeSummaryHandler` | `Summary_Md` |
| Run Tests | `TestRunnerHandler` | `TestResults_Md` |
| Repomix, Repomix Lean | `RepomixHandler` | `Repomix_Xml` (`""` / `_lean`) |
| LLM Handoff Pack | `HandoffPackBuilder.BuildAsync` | `Repomix_Xml` + `_handoff` |
| LLM Project Overview | `HandoffPackBuilder.BuildOverviewAsync` | `Repomix_Xml` + `_overview` |

Findings that shrink the slice:
- `IDialogService.ConfirmAsync` and its Avalonia implementation already exist (added in S1 follow-ups). The WinForms overwrite confirm of Git Changes sits behind `if (false && …)` and never runs, so S2 does **not** call it (no new behaviour; parity only).
- Repomix install help already goes through `IUserInterface.ShowMessage` (`RepomixHandler.ShowInstallationHelp`), which Studio shows as a message dialog. No new dialog; only verified in the manual check.
- Only `PickOpenFileAsync` is new on `IDialogService`.

Out of scope: S3–S5 (settings, recent files tab, prompts/About window); recent-files panel refresh (no tab UI before S4; handlers already register files in `IRecentFilesManager`).

## 2. Affected Files

**`VecTool.Studio.ViewModels/` (new)**
- `Seams/IGitChangesExporter.cs`, `Seams/IFileSizeSummaryExporter.cs`, `Seams/ITestRunner.cs`, `Seams/IRepomixExporter.cs`, `Seams/IHandoffPackService.cs`, `Seams/ISolutionFinder.cs`
- `ActionRunner.cs`, `ActionsViewModel.cs`

**`VecTool.Studio.ViewModels/` (modify)**
- `Seams/IDialogService.cs` — add `PickOpenFileAsync`; `PickFolderAsync(title, startFolder)` (no default value, see §4 F3).
- `ShellUiSink.cs` — `WorkStart`/`WorkFinish` no longer write `IsBusy` (status text and progress only).
- `FolderProfileViewModel.cs` — pass `null` as `startFolder` in its `PickFolderAsync` call.
- `Seams/IHandlerFactory.cs` — add one `Create…` method per new seam.
- `Seams/IOutputPathSuggester.cs` — add `suffix` parameter (no default value) to `SuggestAsync`, add `GetBranchNameAsync`.
- `MainWindowViewModel.cs` — expose `Actions`; drop the two stubs and the `ShowComingLaterAsync`; Convert to MD moves to `ActionsViewModel` (same behaviour).

**`VecTool.Studio/` (new / modify)**
- `Services/GitChangesExporter.cs`, `FileSizeSummaryExporter.cs`, `TestRunnerAdapter.cs`, `RepomixExporter.cs`, `HandoffPackService.cs`, `SolutionFinder.cs` (wrappers, new).
- `Services/HandlerFactory.cs`, `AvaloniaDialogService.cs` (`PickOpenFileAsync`), `OutputPathSuggester.cs`, `ServiceProviderFactory.cs` (registers `ActionRunner`, `ActionsViewModel`, `ISolutionFinder`).
- `MainWindow.axaml` — menu items bound to `Actions.*Command`, with `HotKey` (binds the key) and `InputGesture` (shows the text) Ctrl+M/G/F/T/R (as WinForms). `InputGesture` alone does not bind the key.

**`VecTool.Studio.Tests/` (new / modify)** — `ActionRunnerTests.cs`, `ActionsViewModelTests.cs`; `MainWindowViewModelTests.cs` (stubs removed, Convert tests move, ctor setup loses `_handlers`/`_paths`, `SuggestAsync` setup gets the suffix argument); `FolderProfileViewModelTests.cs` (`PickFolderAsync(Arg.Any<string>(), Arg.Any<string?>())`); `ShellUiSinkTests.cs`.

**Backlog / docs:** `.doc/plans-issues.md` (D3 outcome), `ChangeLog.md` (user-visible actions).

## 3. Architecture & Data Flow

### 3.1 `ActionRunner` (one place for the shared frame)

```csharp
public sealed class ActionRunner
{
    // Frame of every action: guard folders -> busy -> log scope -> body -> error message -> idle.
    Task RunAsync(string commandName, bool requireFolders, Func<Task> body,
                  string errorTitle = "Error", string errorPrefix = "An error occurred: ");
}
```

- Needs `FolderProfileViewModel` (`HasFolders`), `ShellState`, `IDialogService`, `ILogger`.
- No folders and `requireFolders` → warning "Please select one or more folders first." (title "No Folders Selected"), body not run, `IsBusy` untouched.
- `IsBusy = true` at the start of the body, `false` in `finally`. It covers pickers too (double-click cannot open two dialogs; dialogs are modal anyway). This is a small change for Convert to MD (S1 set it after the picker) and settles review item Q6: the runner is the single writer of `IsBusy`. `ShellUiSink.WorkStart/WorkFinish` no longer touch `IsBusy` (status text and progress bar only); otherwise the first handler to finish (MD in Get Git Changes) would re-enable the commands while the other task still runs.
- Exception → logged, `ShowMessageAsync(errorTitle, errorPrefix + ex.Message, Error)`. Run Tests uses "Test Error" / "Test execution failed: " as WinForms.
- Body returns early (cancel, no repo) by simply returning; the frame stays silent.

### 3.2 Seams (UI-agnostic, in the ViewModels project)

```csharp
// Wrappers of Git and Tests call ui.WorkStart(text, config.FolderPaths) before and ui.WorkFinish() in finally (those handlers do not).
interface IGitChangesExporter       { Task ExportAsync(string gitPath, string mdPath, VectorStoreConfig config); }
interface IFileSizeSummaryExporter  { Task ExportAsync(string outputPath, VectorStoreConfig config); }   // Task.Run around the sync handler
interface ITestRunner               { Task<string?> RunAsync(CancellationToken ct); }                    // per-call args bound in the factory
interface IRepomixExporter          { Task<RepomixResult?> ExportAsync(string targetDir, string outputPath, VectorStoreConfig config, RepomixOptions options, CancellationToken ct); }
interface IHandoffPackService       { Task<string?> ResolveRepoRootAsync(string folder);
                                      string? FindActiveFeatureFolder(string repoRoot);
                                      Task<RepomixResult?> BuildAsync(string repoRoot, string? featureFolder, string outputPath);
                                      Task<RepomixResult?> BuildOverviewAsync(string repoRoot, string outputPath); }
interface ISolutionFinder           { string[] Find(VectorStoreConfig config); }   // wraps static Configuration.FindSolutionFiles
```

`IHandlerFactory` gets: `CreateGitChangesExporter()`, `CreateFileSizeSummaryExporter()`, `CreateTestRunner(solutionPath, outputPath, sanitizedBranch, profileName, config)` (config only for `WorkStart` folders), `CreateRepomixExporter()`, `CreateHandoffPackService(firstFolder)` (`GitRunner` needs the folder). Studio's `HandlerFactory` builds them with `new`, as in S1. `PickOpenFileAsync(title, suggestedPath, filters)` returns the path or null on cancel.

`IOutputPathSuggester`: `SuggestAsync(profile, config, fileType, suffix = "")` → `…{profile}_{branch}{suffix}` (Repomix `_lean`, `_handoff`, `_overview`); `GetBranchNameAsync(config)` returns the **raw** branch (`OutputNaming.GetCurrentBranchNameAsync`, `unknown` when no repo). Run Tests passes `OutputNaming.SanitizeFileName(branch) ?? "unknown"` to the handler (as WinForms); the handoff note compares the raw value with `master`/`main`. One more method on an existing seam rather than a new interface (YAGNI).

### 3.3 `ActionsViewModel`

Owns the commands; `CanExecute = !ShellState.IsBusy` (as S1); every body runs inside `ActionRunner`.

- **ConvertToMarkdown** — unchanged from S1.
- **GetGitChanges** — suggest `Git_Md`; pick save (`.md`); md path = same directory + file name of the `Codebase_Md` suggestion; `WorkStart("Generating Git changes and MD export...")` is raised by the exporter; success message lists both paths. No overwrite confirm (see §1).
- **FileSizeSummary** — suggest `Summary_Md`; pick save (filter `Markdown files (*.md)`; WinForms has `*.txt` under an `.md` label, a bug, not copied); export; "Successfully generated file at:\n{path}".
- **RunTests** — `ISolutionFinder.Find(config)`; none → error "Could not find the solution file." (title "Solution Not Found"); several → `PickOpenFileAsync` (filter `*.sln`, suggested = first), cancel → stop; branch via `GetBranchNameAsync`; suggest `TestResults_Md` (title "Save Test Results As..."; WinForms says "Save Git Changes As...", a typo, not copied); `CreateTestRunner(...)` → `RunAsync`. Success message: none (as WinForms; the handler reports the result itself).
- **Repomix / Repomix Lean** — suggest `Repomix_Xml` (suffix `""` / `_lean`), pick save (`.xml`), target dir = first folder; `RepomixOptions()` or `RepomixOptions.Lean`; result → `ShowRepomixSuccess`.
- **LLM Handoff Pack** — `ResolveRepoRootAsync(first folder)` (null → stop; the service shows the reason); `PickFolderAsync("Select the feature folder for the handoff pack")` (WinForms starts in `FindActiveFeatureFolder ?? .doc ?? repoRoot`; `PickFolderAsync` has no start folder, **gap**, see §4 E1); suggest path (suffix `_handoff`); `BuildAsync`; note "You are on the base branch: only uncommitted and untracked files were included.\n" when branch is `master`/`main`; footer "Check the pack for secrets before uploading it.".
- **LLM Project Overview** — as above without the folder picker, `BuildOverviewAsync`, suffix `_overview`.
- **Shortcuts:** Ctrl+M Convert, Ctrl+G Git Changes, Ctrl+F File Size, Ctrl+T Run Tests, Ctrl+R Repomix (Lean, Handoff, Overview have none, as WinForms).
- `ShowRepomixSuccess(result, headline, note, footer)`: `null` result → silent (the handler already showed the reason); else "{headline}\n{path}\n(~N tokens | token count unknown)\n{note}{footer}", title "Success".

### 3.4 Sharing and SOLID

- `ActionRunner` removes seven copies of the try/catch/busy frame (DRY, SRP: the VM states *what* an action does, the runner *how it is framed*).
- New action = new command + menu item (OCP). VM depends on seams only (DIP). `GetTotalFolders` (backlog D3): a third copy is not needed in S2, because progress counting stays in `ShellUiSink`; D3 stays open.

## 4. Edge Cases & Risks

- **E1 Folder picker start location:** `PickFolderAsync(title, startFolder)` gets a `string? startFolder` (Avalonia `SuggestedStartLocation`; null = default). No default parameter value: NSubstitute setups are expression trees and cannot omit optional arguments (CS0854), so callers and the existing setups pass it explicitly (F3). Same for `SuggestAsync(..., suffix)`.
- **E2 Cancel anywhere** (save, open, folder picker) → no message, `IsBusy` reset (frame `finally`).
- **E3 Re-entrancy:** all seven commands disabled while `IsBusy`; the runner sets it before the first dialog.
- **E4 Git parallel run:** the git task runs on `Task.Run`, MD export on the caller as in WinForms; both write through the same `IUserInterface`/sink (all UI posts are marshalled, S1 F1). If one throws, `Task.WhenAll` surfaces the first exception → error message; the other output file may still exist (as WinForms).
- **E5 Repomix missing / `npx` slow:** handler shows the install-help message and returns `null`: runner stays silent. The `CancellationToken` is `None` (no cancel button yet); a long Repomix run blocks only by `IsBusy`, not the UI thread.
- **E6 Test run output:** the handler can run minutes; progress text comes from `WorkStart`. A hung `dotnet test` cannot be cancelled in S2 (same as WinForms).
- **E7 No repo / first folder not a git repo:** `ResolveRepoRootAsync` returns null (handler shows why); suggester's branch is `unknown`.
- **E8 Null-safety:** `CurrentConfig.FolderPaths` empty is guarded by `requireFolders`; `SelectedProfile` null → `"default"` (as S1).
- **E9 Recent files:** handlers register output in `IRecentFilesManager` (shared with WinForms); no panel refresh until S4.
- **R1 Behaviour change:** `IsBusy` now covers the save dialog of Convert to MD (see §3.1); the S1 tests that check `IsBusy` after the picker are adapted.

## 5. Verification Strategy — Rules & Examples

Plain NUnit + Shouldly + NSubstitute in `VecTool.Studio.Tests`; test names grouped by rule (`ActionRunner_…`, `GitChanges_…`) so they can become Gherkin later. No Example Mapping.

**`ActionRunnerTests`**
- NoFolders_ShowsWarning_BodyNotRun_IsBusyStaysFalse
- Success_SetsBusyDuringBody_ResetsAfter
- BodyThrows_ShowsErrorWithPrefix_ResetsBusy
- CustomErrorTitleAndPrefix_AreUsed
- RequireFoldersFalse_RunsBodyWithoutFolders

**`ActionsViewModelTests`** (all seams mocked)
- Convert tests moved from `MainWindowViewModelTests` (still green, unchanged expectations except the busy timing).
- GitChanges_Cancel_NothingExported; GitChanges_Success_BothPathsInMessage_MdPathInSameDirectory.
- FileSize_Success_ExportsWithPickedPath.
- RunTests_BranchWithSlash_PassesSanitizedName; RunTests_NoSolution_ShowsError; RunTests_OneSolution_NoPicker; RunTests_ManySolutions_UsesPickedFile; RunTests_PickerCancel_NothingRuns; RunTests_Throws_ShowsTestError.
- Repomix_Normal_UsesDefaultOptions_EmptySuffix; Repomix_Lean_UsesLeanOptions_LeanSuffix; Repomix_NullResult_NoMessage; Repomix_Success_MessageHasPathAndTokens (known and unknown token count).
- Handoff tests mock `GetBranchNameAsync`. Handoff_NoRepoRoot_Stops; Handoff_FolderCancel_Stops; Handoff_OnMaster_AddsBaseBranchNote; Handoff_OnFeatureBranch_NoNote; Handoff_Success_HasSecretsFooter.
- Overview_Success_UsesOverviewSuffix.
- Convert_IsBusyDuringSaveDialog (R1).
- Commands_DisabledWhileBusy (all seven).

**`ShellUiSinkTests`:** Sink_WorkStartFinish_DoNotTouchIsBusy.

**Wrappers (`VecTool.Studio/Services`)** — thin, no logic, covered by the manual check (same decision as `MarkdownExporter` in S1).

**Guided manual check (Phase 3 end, with the user)** on a copy of a small repo with a feature folder, output to the Generated folder: run each action once from the Studio menu; expected: save dialog with `{profile}_{branch}…` name, success message, file exists and is non-empty, entry in recent files. Extra: Repomix with `npx` blocked (rename PATH entry or offline) shows the install-help message; Run Tests on a two-solution folder shows the open-file picker; Handoff on `master` shows the base-branch note.

## 6. Diagrams

```plantuml
@startuml
title S2 action flow (all seven actions share the frame)
start
:User clicks menu item;
:ActionsViewModel command (CanExecute = not busy);
partition "ActionRunner frame" {
  if (folders selected?) then (no)
    :Warning "Please select one or more folders first.";
    stop
  endif
  :IsBusy = true, log scope (CommandName);
  :body();
  note right
    body per action:
    suggest path (IOutputPathSuggester)
    pick file/folder (IDialogService)
    cancel => return silently
    seam call (handler wrapper)
    success message
  end note
  if (exception?) then (yes)
    :Error message;
  endif
  :IsBusy = false (finally);
}
stop
@enduml
```

```plantuml
@startuml
title S2 components
component "MainWindow (axaml)" as W
component "ActionsViewModel" as A
component "ActionRunner" as R
component "Seams (IGitChangesExporter, ...)" as S
component "HandlerFactory + wrappers" as F
component "Handlers / Core" as H
W --> A : commands
A --> R
A --> S
F ..|> S
F --> H
@enduml
```
