# Spec review — Avalonia parity S2

Reviewed: `spec.md` against `OaiUI/MainForm/MainForm.MenuActions.cs`, `MainForm.GitOperations.cs`, the Studio ViewModels/Services/Tests, `ShellUiSink`, `OutputNaming`, the handlers' `WorkStart`/`WorkFinish` calls.
No issue file exists in the folder; decisions were taken from spec.md §header.

## Verdict: needs changes (2 high, 2 medium, 3 low). Design stays; all fixes are small.

## Findings

### F1 (High) — `ShellUiSink` also writes `IsBusy`; spec §3.1 says the VM is the only writer
`ShellUiSink.WorkStart` sets `IsBusy = true`, `WorkFinish` sets `IsBusy = false` (`VecTool.Studio.ViewModels/ShellUiSink.cs:26-45`). `MDHandler`, `FileSizeSummaryHandler`, `RepomixHandler` call both. Consequence in Get Git Changes: the MD handler finishes first, `WorkFinish` sets `IsBusy=false` while the git task still runs, so all seven commands are enabled again (breaks E3) and the runner's `finally` is no longer the single reset. Same for Convert to MD today (harmless there, one task).
Proposed change: the sink stops writing `IsBusy` (status text and progress only); `ActionRunner` is the sole writer. Add `ShellUiSink.cs` + `ShellUiSinkTests.cs` to §2 and a test `Sink_WorkStartFinish_DoNotTouchIsBusy`.

```diff
-- `IsBusy = true` at the start of the body, `false` in `finally`. ... handler `WorkStart/WorkFinish` still drive the progress bar through the sink.
+- `IsBusy = true` at the start of the body, `false` in `finally`. `ShellUiSink.WorkStart/WorkFinish` no longer touch `IsBusy` (status text and progress bar only), so the runner is the single writer.
```

### F2 (High) — nobody owns `WorkStart`/`WorkFinish` for Run Tests (and Git is half-owned)
`TestRunnerHandler` and `GitChangesHandler` never call `WorkStart`/`WorkFinish`; WinForms does it in the click handler (`"Running unit tests..."`, `"Generating Git changes and MD export..."`, `WorkFinish` in `finally`). Spec §3.3 says the git exporter raises it (ok) but E6 says "progress text comes from `WorkStart`" for tests with no owner; `WorkFinish` is not assigned for either. Without it the status bar keeps the last text and progress stays.
Proposed: the `IGitChangesExporter` and `ITestRunner` wrappers call `WorkStart(text, config.FolderPaths)` before and `WorkFinish()` in `finally` (wrappers already have `IUserInterface`). Name this in §3.2. `ITestRunner.RunAsync` has no config: pass folders at `CreateTestRunner(...)` or add the wrapper's text only without folders (`WorkStart` needs a folder list: give it `config.FolderPaths`, so add `config` to `CreateTestRunner`).

### F3 (Medium) — optional parameters break the existing NSubstitute tests
Spec adds `suffix = ""` to `SuggestAsync` (§3.2) and `startFolder` as optional to `PickFolderAsync` (E1). NSubstitute setups are expression trees, which cannot omit optional arguments (CS0854). Existing: `MainWindowViewModelTests.cs:35` (`SuggestAsync` with 3 args) and `FolderProfileViewModelTests.cs:250,257,268,282,296` (`PickFolderAsync(Arg.Any<string>())`), plus the call in `FolderProfileViewModel.cs:199`.
Proposed: no default values on the interfaces; callers pass `""` / `null` explicitly and the five+one test lines get the extra `Arg.Any<>()`. Add `FolderProfileViewModel.cs` and `FolderProfileViewModelTests.cs` to §2.

### F4 (Medium) — "the same branch string the name uses" is ambiguous (raw vs sanitized)
WinForms passes the **sanitized** branch to `TestRunnerHandler` (`feature/x` → `feature_x`) but compares the **raw** branch with `master`/`main` for the handoff note. `OutputNaming.GetCurrentBranchNameAsync` returns raw; `BuildBaseName` sanitizes.
Proposed wording for §3.2: `GetBranchNameAsync` returns the raw branch (`unknown` on failure). Run Tests passes `OutputNaming.SanitizeFileName(branch) ?? "unknown"` to the handler; the handoff compares the raw value. Add a test `RunTests_BranchWithSlash_PassesSanitizedName`.

### F5 (Low) — WinForms File Size filter is a bug, spec is silent
WinForms: `"Text files (*.md)|*.txt|..."` (label `.md`, pattern `.txt`). Spec should say Studio uses `Markdown files (*.md)` (not copied, like the Run Tests title typo).

### F6 (Low) — keyboard shortcuts
WinForms has Ctrl+M/G/F/T/R. Studio's menu has no `InputGesture` today (S1 skipped it). Spec does not say whether S2 adds them. Recommendation: add gestures in S2 (one attribute per menu item, parity); otherwise state "out of scope" in §1.

### F7 (Low) — §2 incomplete / test gaps
- `MainWindowViewModel` ctor loses `_handlers`/`_paths` (moved to `ActionsViewModel`): `MainWindowViewModelTests` setup changes; `ServiceProviderFactory` registers `ActionRunner`, `ActionsViewModel`, `ISolutionFinder` (§2 lists the file, not what).
- R1 (busy now covers the Convert save dialog) has no new test: add `Convert_IsBusyDuringSaveDialog`.
- `Handoff_*` tests need `GetBranchNameAsync` mocked: say so.

## Checked, no finding
- Output types and suffix handling (`{vs}_{branch}{suffix}` + `Repomix_Xml`) match WinForms.
- Handoff order (repo root → folder picker → save → branch → build) matches; cancel paths silent.
- Dead `if (false && …)` overwrite confirm correctly not ported.
- Scope: nothing beyond the request; seam count follows the agreed decision A.
- Diagrams match §3.
