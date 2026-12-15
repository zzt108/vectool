# Todo — Avalonia parity S2 (actions)

Spec: `spec.md` (+ `spec-review.md`, all findings already folded in). Branch: `feature/avalonia-parity-s2`. Plain NUnit tests in `VecTool.Studio.Tests` (no Example Mapping). Each task ends green: `dotnet build VecTool.sln` + `dotnet test VecTool.Studio.Tests`.

## A. Seam changes on existing code

- [x] **T1 Explicit-argument seams.** `IDialogService.PickFolderAsync(title, string? startFolder)` (no default), add `PickOpenFileAsync(title, suggestedPath, filters)`; `IOutputPathSuggester.SuggestAsync(..., string suffix)` (no default) + `GetBranchNameAsync(config)` (raw branch, `unknown` on failure). Update `FolderProfileViewModel` call (`null`), `AvaloniaDialogService` (start location + open picker), `OutputPathSuggester`, and the existing test setups (`FolderProfileViewModelTests` x5, `MainWindowViewModelTests` ctor setup).
  - **Verification:** solution builds; existing 31 Studio tests still green.
- [x] **T2 Sink stops writing `IsBusy`.** `ShellUiSink.WorkStart/WorkFinish`: status text and progress only. Test `Sink_WorkStartFinish_DoNotTouchIsBusy` (written first, red, then green). Adapt any S1 test that expected the sink to set `IsBusy`.
  - **Verification:** `ShellUiSinkTests` green incl. the new test.

## B. Runner and seams (ViewModels project)

- [x] **T3 `ActionRunner` + `ActionRunnerTests`.** Frame per spec §3.1: folder guard (warning, title "No Folders Selected"), `IsBusy` true/false in `finally`, log scope, error message with custom title/prefix, silent early return. Five tests from spec §5.
  - **Verification:** 5 `ActionRunnerTests` green.
- [x] **T4 New seam interfaces.** `IGitChangesExporter`, `IFileSizeSummaryExporter`, `ITestRunner`, `IRepomixExporter`, `IHandoffPackService`, `ISolutionFinder` in `Seams/`; matching `Create…` methods on `IHandlerFactory` (`CreateTestRunner(solutionPath, outputPath, sanitizedBranch, profileName, config)`, `CreateHandoffPackService(firstFolder)`).
  - **Verification:** ViewModels project builds (Studio project not yet; its factory comes in T10).

## C. `ActionsViewModel` (test first, one action at a time)

- [x] **T5 Skeleton + Convert to MD moved.** `ActionsViewModel` with `ConvertToMarkdownCommand` running inside `ActionRunner`; `MainWindowViewModel` exposes `Actions`, loses `_handlers`/`_paths`, the two stubs and `ShowComingLaterAsync`. Move the Convert tests from `MainWindowViewModelTests`; add `Convert_IsBusyDuringSaveDialog` (R1); adapt the S1 busy-timing tests.
  - **Verification:** moved Convert tests + `Convert_IsBusyDuringSaveDialog` green; `MainWindowViewModelTests` setup compiles without `_handlers`/`_paths`.
- [x] **T6 Get Git Changes + File Size Summary.** Tests: `GitChanges_Cancel_NothingExported`, `GitChanges_Success_BothPathsInMessage_MdPathInSameDirectory`, `FileSize_Success_ExportsWithPickedPath`. Then the commands (filter `Markdown files (*.md)` for File Size).
  - **Verification:** the 3 tests green.
- [x] **T7 Run Tests.** Tests: `RunTests_BranchWithSlash_PassesSanitizedName`, `_NoSolution_ShowsError`, `_OneSolution_NoPicker`, `_ManySolutions_UsesPickedFile`, `_PickerCancel_NothingRuns`, `_Throws_ShowsTestError` (title "Test Error", prefix "Test execution failed: "). Then the command.
  - **Verification:** the 6 tests green.
- [x] **T8 Repomix / Repomix Lean + `ShowRepomixSuccess`.** Tests: `Repomix_Normal_UsesDefaultOptions_EmptySuffix`, `_Lean_UsesLeanOptions_LeanSuffix`, `_NullResult_NoMessage`, `_Success_MessageHasPathAndTokens` (known and unknown token count). Then the two commands.
  - **Verification:** the Repomix tests green.
- [x] **T9 Handoff Pack + Project Overview.** Tests (mock `GetBranchNameAsync`): `Handoff_NoRepoRoot_Stops`, `_FolderCancel_Stops`, `_OnMaster_AddsBaseBranchNote`, `_OnFeatureBranch_NoNote`, `_Success_HasSecretsFooter`, `Overview_Success_UsesOverviewSuffix`. Then both commands. Finish with `Commands_DisabledWhileBusy` (all seven).
  - **Verification:** Handoff/Overview tests + `Commands_DisabledWhileBusy` green.

## D. Studio wiring (no unit tests, thin wrappers; covered by the manual check)

- [x] **T10 Wrappers + factory.** `Services/GitChangesExporter`, `FileSizeSummaryExporter`, `TestRunnerAdapter`, `RepomixExporter`, `HandoffPackService`, `SolutionFinder`; Git and Test wrappers call `ui.WorkStart(text, config.FolderPaths)` and `WorkFinish()` in `finally`. `HandlerFactory` creates them with `new`.
  - **Verification:** `dotnet build VecTool.sln` green, no new warnings in Studio.
- [x] **T11 DI + menu.** `ServiceProviderFactory` registers `ActionRunner`, `ActionsViewModel`, `ISolutionFinder`; `MainWindow.axaml` menu items bound to `Actions.*Command` with `InputGesture` Ctrl+M/G/F/T/R.
  - **Verification:** `dotnet build` green; `dotnet test VecTool.Studio.Tests` all green; Studio starts (smoke: window opens, menu shows seven items with shortcuts).

## E. Docs and closing

- [x] **T12 Docs.** `ChangeLog.md` (user-visible actions); `.doc/plans-issues.md` (D3 stays open, note outcome); CLAUDE.md Project line for Studio (S2 done) if applicable.
  - **Verification:** entries present; no stale "no Git/size/Repomix/handoff/tests" text.
- [x] **T13 Full regression.** `dotnet test VecTool.sln`; only the 5 known red `UnitTests` may fail.
  - **Verification:** counts reported against the baseline (UnitTests 511 pass / 5 fail; Studio 31+new; Docx 3; Pdf 3).
- [x] **T14 (manual, with the user) Guided manual check.** Prepare per CLAUDE.md Manual check slot and the Generated-folder memory: copy of a small repo with a feature folder, `manual-check.md`, steps for each action, plus extras (Repomix with `npx` blocked, two-solution folder, Handoff on `master`).
  - **Verification:** each action produces a non-empty file named `{profile}_{branch}…`, a success message, a recent-files entry; extras show install-help message, open-file picker and base-branch note. Outcome recorded in `manual-check.md`.
