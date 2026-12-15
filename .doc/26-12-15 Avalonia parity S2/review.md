# Review — Avalonia parity S2 (actions)

Phase 4, 2026-12-15. Compared: working tree + untracked files vs `HEAD` (`29d0ff8`, base `master` at `7d23baa`) against `spec.md`. Nothing is committed yet (17 modified, 21 new files).

## 1. Summary & verdict

**Verdict: pass.** The code matches the spec; build and tests are green except the 5 known red `UnitTests`. The guided manual check passed. F1 (keyboard shortcuts) was fixed and re-checked by the user: passed. F3 (`main` test case), F5 (backlog entry) and the spec wording of F1 were done after the review. Phase 5 skipped by the user.

- Build: `dotnet build VecTool.sln` 0 errors, 21 warnings, none from the S2 files (see F5).
- Tests: `VecTool.Studio.Tests` 65 pass (31 before S2), Docx 3, Pdf 3, `UnitTests` 512 pass / 3 skipped / 5 fail (the known 5: 3 in `MarkdownExportHandlerMockTests`, 2 in `ConvertSelectedFoldersToMDTests`; baseline said 511 pass, the +1 is a timing-sensitive test).
- Manual check: ran with the user, see `manual-check.md`. 7 actions + cancel ok; step 8 (busy greying) too fast to see; step 10 (no Repomix) skipped; shortcuts failed, fixed, not yet re-checked.

## 2. Spec compliance

| Spec item | State |
|---|---|
| §2 new seams (6) + `ActionRunner` + `ActionsViewModel` | done, as specified |
| §2 `PickOpenFileAsync`, `PickFolderAsync(title, startFolder)`, `SuggestAsync(..., suffix)`, `GetBranchNameAsync` | done, no default values |
| §2 `ShellUiSink` no longer writes `IsBusy` | done, covered by `Sink_WorkStartFinish_DoNotTouchIsBusy` |
| §2 `MainWindowViewModel` exposes `Actions`, stubs and `ShowComingLaterAsync` gone | done |
| §2 six wrappers in `Services/` + `HandlerFactory` + DI | done |
| §2 menu items bound to `Actions.*Command`, Ctrl+M/G/F/T/R | done, **deviation**: `HotKey` added next to `InputGesture` (F1) |
| §3.1 runner frame (guard, busy in `finally`, log scope, error title/prefix) | done |
| §3.3 per-action behaviour, texts, filters, titles | done; WinForms typos (`*.txt` filter, "Save Git Changes As...") not copied, as specified |
| §4 E1-E9, R1 | handled; E5/E7 observed in code only (see F2) |
| §5 all 27 listed tests | all exist (grep by name) and pass |
| §5 manual check incl. extras | done except step 10 (F2) |
| T12 docs | `CHANGELOG.md` entry, `plans-issues.md` D3 note, CLAUDE.md already says S1+S2 |

## 3. Findings

| # | Severity | Finding | Proposal |
|---|---|---|---|
| F1 | **Medium** | `InputGesture` on a `MenuItem` only prints the shortcut text, it does not bind the key. Found in the manual check; fixed with `HotKey="Ctrl+X"`. Not re-checked by the user, yet `todo.md` T14 is `[x]`. The spec (§2, §3.3) still says `InputGesture`. | User presses Ctrl+M/G/F/T/R once in Studio; then record it in `manual-check.md`. Fix spec wording to `HotKey` + `InputGesture`. |
| F2 | Low | Manual step 10 (Repomix missing, install-help message) skipped; unit tests do not reach it either (the message comes from the unchanged `RepomixHandler`). | Accept: code path is WinForms code, unchanged. Or run it with the session-local PATH command, user's choice. |
| F3 | Low | `Handoff_OnMaster_AddsBaseBranchNote` covers `master`; the `main` branch of `branch is "master" or "main"` has no test. | One more test case (`TestCase("main")`) if wanted. |
| F4 | Low | `LlmHandoffPack` and `LlmProjectOverview` both repeat "create service, resolve repo root, stop on null". | Candidate for Phase 6 (small DRY), not a bug. |
| F5 | Info, pre-existing | `NU1903`: `Tmds.DBus.Protocol 0.21.2` (transitive, via Avalonia) has a known high-severity advisory (GHSA-xrw6-gwf8-vvr9). `CS8625` at `FolderProfileViewModelTests.cs:80` is old (the line is not in the diff). | Log the NU1903 in `.doc/plans-issues.md`; bump Avalonia/the package in its own task. |
| F6 | Info | All S2 work is uncommitted. | Commit only when the user asks (full message shown first). |

No logic error, memory leak or missing guard found in the new code:
- The runner is the only writer of `IsBusy`; the guard branch returns before setting it; `finally` always resets it.
- The singleton `ActionsViewModel` subscribes to `ShellState` once and lives as long as the app: no leak.
- Cancel paths return silently in every action; the null Repomix result stays silent by design.
- Git changes: if one of the two parallel tasks throws, the other output file may exist (documented E4, same as WinForms).

## 4. Recommended follow-ups

1. F1: the user's re-check of the shortcuts (blocks nothing else; Phase 5 can start meanwhile).
2. F5: backlog entry for the vulnerable transitive package.
3. Optional: F3 test case, F4 in Phase 6.

## 5. Diagrams (as built)

Flow and components match the spec diagrams; deviations are marked.

```plantuml
@startuml
title S2 as built: action flow
start
:Menu click or HotKey (Ctrl+M/G/F/T/R);
note right: deviation: HotKey added (spec: InputGesture only)
:ActionsViewModel command (CanExecute = not IsBusy);
partition "ActionRunner.RunAsync" {
  if (requireFolders and no folders?) then (yes)
    :Warning "No Folders Selected";
    stop
  endif
  :IsBusy = true;
  :body: suggest path, pick file/folder,\ncancel => return, seam call, success box;
  if (exception?) then (yes)
    :Error box (title/prefix per action);
  endif
  :IsBusy = false (finally);
}
stop
@enduml
```

```plantuml
@startuml
title S2 as built: components
component "MainWindow.axaml\n(HotKey + InputGesture)" as W
component "ActionsViewModel" as A
component "ActionRunner" as R
component "Seams (6 new + IDialogService,\nIOutputPathSuggester, IHandlerFactory)" as S
component "HandlerFactory + 6 wrappers\n(GitChangesExporter, TestRunnerAdapter, ...)" as F
component "Handlers / Core" as H
component "ShellUiSink\n(status + progress only)" as K
W --> A : commands
A --> R
A --> S
F ..|> S
F --> H
H --> K : IUserInterface
component "ShellState (IsBusy)" as B
R --> B : single writer
@enduml
```

## 6. Follow-ups done

- F1 passed (user, 2026-12-15); spec §2 now says `HotKey` + `InputGesture`.
- F3: `Handoff_OnMaster_AddsBaseBranchNote` has `TestCase("master")` and `TestCase("main")`; Studio tests 66 green.
- F5: entry added to `.doc/plans-issues.md`.
- F2 accepted, F4 left for Phase 6 (not run).
