# Test quality — Avalonia parity S3b: remembered test solution and include filter (Phase 5)

Branch `feature/s3b-test-solution-include-filter`, working tree vs `HEAD` (`0c4b13f`, the S3b docs commit; S3a is on this branch's history and was reviewed in its own `test-quality.md`). Reviewed 2026-12-17 with the `test-review` skill (checklist `process.md` §5, coverage §11). Findings of `review.md` are referred to, not repeated.

## 1. Summary & verdict

**Verdict: one `[HIGH]` silent-green test (Q1: the example row added for the F1 fix cannot fail) and one `[HIGH]` coverage gap (C1: the Repomix include warning the rule promises is never run by a test). Everything else is MED or LOW. Recommended: fix Q1, Q2, Q3 and C1 before the commit; the rest is optional.**

Runs (all green, with coverage): `UnitTests` 567 pass + 3 skipped, `VecTool.Specs` 134, `VecTool.Studio.Tests` 277.

`.doc/rules-overview.md` matches the diff: `Meta.OverviewCurrent` is green; totals ✅ 27 · ◐ 1 (a Meta rule) · ❌ 0. All 9 rules of spec §5 are listed and ✅ (`RunTests.SolutionDiscovery` 4 examples, `PickerWhenNotUnique` 4, `RememberedSolution` 5, `Exclusions.IncludeFilter` 11, `RepomixExclusions.IncludeGlobs` 10, `HandoffIgnoresIncludeFilter` 2, `ExclusionSettings.TestSolution` 4; `EditsSelectedProfile` and `AllConsumersUseEffective` gained one scenario each). None is `@partial`, `@defect` or `@deprecated`.

## 2. Checklist findings (only failures)

| ID | Sev | Item | Where | Finding | Proposal |
|---|---|---|---|---|---|
| Q1 | HIGH | 1 can it fail, 11 silent-green cells | `Exclusions.feature` row `" *.cs "` → `a.cs exported`; `IncludeFilterSteps.Split` | `Split` trims every entry that is not whitespace-only, so production receives `*.cs`, never `" *.cs "`. The row was added as the F1 regression guard (`review.md` F1) but stays green with the F1 fix removed. | `Split` keeps entries as written (no `Trim`); the other rows have no edge spaces, so nothing else changes. Then a break check: undo the `.Select(p => p.Trim())` in `IsFileIncluded`, see the row go red (non-empty `git diff` first), restore. |
| Q2 | MED | 2 independent oracle, 10 logic in steps | `IncludeFilterSteps.Exported` | The step computes `IsFileIncluded && !IsFileExcluded` itself. The rule's "Exclusions win over the include list" is the combination, and production does it in `FileValidator.IsFileExcluded(fileName, config)`. If `FileValidator` combined them wrongly, rows `x.g.cs not exported` stay green. | `Exported` = `!FileValidator.IsFileExcluded(file, _config)` (public static, Specs already references Handlers). |
| Q3 | MED | 1 can it fail | `RunTests.feature` "A cancelled picker runs nothing and stores nothing"; `ActionsViewModelTests.RunTests_PickerCancel_NothingStored` | Both assert only absences (no run, nothing stored). `ActionRunner` catches every exception (`ActionRunner.cs:49`), so a flow that throws before the picker is green too. The step `Then the picker was shown` exists but no scenario uses it. | Add `And the picker was shown` to the cancel scenario; in the unit test `Received(1).PickOpenFileAsync(...)` and `DidNotReceive().ShowMessageAsync(...)` with `MessageType.Error`. |
| Q4 | MED | gap vs rule wording | `RunTests.SolutionDiscovery` | The description says "each selected folder, its repository root and every folder above them"; the 4 examples cover extensions and "no subfolders" only. `ThenFound` drops every hit outside the fixture folder, so the upward walk cannot be observed, and the repository-root branch (`Core/Helpers/Configuration.cs:48-49`) never runs (see C3). | Two examples with a nested fixture: `outer/A.sln` + selected `outer/inner` → `A.sln` found; `repo/.git` + `repo/R.sln` + selected `repo/src` → `R.sln` found. Needs a Given that selects a subfolder of the fixture (new phrase, reason: the rule talks about ancestors). Alternative: tag the rule `@partial` with `Gaps: upward walk, repository root`. |
| Q5 | LOW | 8 duplicates | `ActionsViewModelTests` (7 new Run Tests tests) vs `RunTests.feature` (9 scenarios) | Same cases twice: picked stored, one hit, cancel, remembered exists, missing/blank, profile switch. The project rule keeps rule behaviour in `VecTool.Specs`; spec §5 asked for both, so this was intended. | Accept for now; when one side changes, delete the unit-test copy rather than update both. |
| Q6 | LOW | 4 exact | `RepomixArgumentsTests.IncludeAndIgnoreGlobs_AppearTogether`, `RepomixIncludeBuilderTests.Build_IgnoreBuilderMessagesAreUnchanged` | `ShouldContain` on parts; the order of `--ignore` / `--include` and the full message are not pinned. The second test checks the ignore builder from inside the include builder's fixture. | Assert the full argument line, as `IncludeGlobs_AreQuotedAndCommaJoined` does; move the ignore-message test to the ignore builder's tests. |
| Q7 | LOW | 3 name | `ExclusionSettings.TestSolution` "A solution picked in Run Tests shows up without a profile switch" | The `When` calls `FolderProfileViewModel.UpdateTestSolutionAsync` directly, not Run Tests; the step comment says so. The Run Tests → store link is covered by `RunTests.RememberedSolution`, so the pair proves the behaviour. | Accept, or rename the step to "the profile store saves the solution {} for the profile {}". |
| Q8 | LOW | formatting | `Exclusions.feature`, last row of the `IncludeFilter` Examples | Indented 6 spaces instead of 8; Gherkin does not care, readers do. | Re-indent with the Q1 fix. |

Passed checks worth noting: temp folders unique per scenario/test and removed (`RunTestsSteps.CleanUp`, `IncludeFilterSteps.CleanUp`, `_tempBase` per test); no culture, clock or registry dependence; text cells are quoted (`TextArg`), `(null)` not needed; the `|` separator in `RepomixExclusions` is explained in a comment (a pattern may contain a comma); the include round trip (`"*.cs\n\n *.md "` → `*.cs,*.md`) would fail on an untrimmed or empty stored entry, because the join is exact; `Clear` asserts exactly 1 save; the profile-switch scenario asserts both profiles. New step phrases (`RunTestsSteps`, `IncludeFilterSteps`, include/solution steps in `SettingsSteps` and `RepomixSteps`) are new vocabulary for new rules; no near-duplicate of an existing phrase.

## 3. Coverage

Command (3 runs, results outside the repo):

```powershell
dotnet test <UnitTests/UnitTests.csproj | VecTool.Specs | VecTool.Studio.Tests> --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov-s3b
pwsh -File ...\test-review\templates\coverage\Get-CoverageSummary.ps1 -Path <scratchpad>\cov-s3b -Base HEAD
```

Totals (merged), compared with the S3a report (`.doc/26-12-17 Avalonia parity S3/test-quality.md`):

| Assembly | Lines | Branches | S3a lines → now |
|---|---|---|---|
| Configuration | 87.2 % (790/906) | 78.6 % (302/384) | 85.4 % → 87.2 % |
| Core | 70.9 % (900/1270) | 63.4 % (258/407) | 69.6 % → 70.9 % |
| Handlers | 54.8 % (1254/2290) | 51.8 % (413/798) | 53.1 % → 54.8 % |
| VecTool.Studio.ViewModels | 91.2 % (1799/1972) | 84.0 % (598/712) | 89.7 % → 91.2 % |

No drop. Changed files (whole file): `RepomixIncludeBuilder` 100 % / 100 %, `VectorStoreConfig.Filtering` 96 %, `ActionsViewModel` 95 %, `FolderProfileViewModel` 94 %, `ExclusionSettingsViewModel` 92 %, `Configuration.cs` 85 %, `FileValidator` 80 %, `RepomixHandler` 25 % (the process-running `RunRepomixAsync`, pre-existing). Only ranges inside or next to S3b's changed lines are assessed below.

### Uncovered ranges that carry a risk

| ID | Location | What the code does | Risk if it is wrong | Sev | Proposal |
|---|---|---|---|---|---|
| C1 | `Handlers/RepomixHandler.cs:84-94` (in `RunRepomixAsync`) | Shows "Include list not fully applied to Repomix" with the skipped patterns, plus "No pattern could be applied: Repomix exports every file…" when no glob is left | The rule `RepomixExclusions.IncludeGlobs` promises the warning. If it is not shown, a profile with only `*.` gets a Repomix export of every file, silently, while Markdown export honours the list. Scenarios check only `Skipped.Count`; the manual check never triggered it. | HIGH | Same move as S3a's C1: extract `internal static string? IncludeWarning(RepomixIncludeResult)` and add a `Then the Repomix include warning says {}` to the Outline (one row with globs left, one with none). |
| C2 | `VecTool.Studio.ViewModels/Settings/ExclusionSettingsViewModel.cs:144` (`CanClearTestSolution`) | Enables Clear only when a solution is stored | A wrong condition disables Clear when it is needed (or enables it on "(none)"). `ExecuteAsync` in the steps skips `CanExecute`, so the line never runs. | MED | Add `ClearTestSolutionCommand.CanExecute(null)` checks to the "(none)" and "is shown" scenarios, or one Studio test. |
| C3 | `Core/Helpers/Configuration.cs:48-49` | Adds the repository root of a selected folder to the discovery roots | Part of the rule's wording; a regression would miss a solution at the repo root when a subfolder is selected (the picker would then appear). | MED | Covered by the Q4 examples. |
| C4 | `VecTool.Studio.ViewModels/ActionsViewModel.cs:176` (`FolderPaths.FirstOrDefault() ?? ""`) | Picker start path when the profile has no folder | Unreachable through the UI: `CanRunAction` needs a selected folder. | LOW | Accept (guard for an impossible state). |
| C5 | `Configuration/VectorStoreConfig/VectorStoreConfig.Filtering.cs:57-58` (`if (pattern is null) continue;` in `FirstMatch`) | Skips a `null` entry in `ExcludedFiles` (`review.md` F3) | Only hand-edited JSON reaches it; before S3b the throw was swallowed by `FileValidator`. | LOW | Accept, or one `UnitTests` case next to `IncludeFilterTests` (`ExcludedFiles = [null, "*.md"]`). |
| C6 | `Handlers/RepomixHandler.cs:398` (`config?.IncludedFiles ?? []`) | Null profile → no include globs | Contained: no profile means no list. | LOW | Accept. |

Partly covered branches elsewhere in the changed files (`FolderProfileViewModel.cs:117` removed profile in `UpdateExclusionsAsync`, `ActionsViewModel.cs:149` save picker cancelled, `Configuration.cs:65-68` probe error catch, `Filtering.cs:31/48` `GetFileName ?? fileName`) are pre-existing code next to the change, not S3b logic.

### Changed files with no coverage data

- `VecTool.Studio/Services/SolutionFinder.cs` — `Exists` is `File.Exists(path)`, `Find` delegates to `Configuration.FindSolutionFiles` (covered). LOW, accept: plain delegation in the UI host.
- `Configuration/VectorStoreConfig/IVectorStoreConfig.cs`, `VecTool.Studio.ViewModels/Seams/ISolutionFinder.cs` — interfaces, no executable lines. Nothing to measure.

## 4. Rules overview vs diff

Current and consistent (see §1). Rule wording is unchanged from what the user approved, including the `EditsSelectedProfile` change ("presets, extras and the include list").

## 5. Recommended follow-ups (become Phase 2 tasks if accepted)

1. Q1 — `IncludeFilterSteps.Split` stops trimming; break check on the F1 fix; re-indent the row (Q8).
2. C1 — `IncludeWarning` extracted + 2 example rows under `RepomixExclusions.IncludeGlobs`.
3. Q3 — `And the picker was shown` in the cancel scenario; stricter `RunTests_PickerCancel_NothingStored`.
4. Q2 — `Exported` goes through `FileValidator.IsFileExcluded`.
5. Q4 + C3 — two upward-walk / repository-root examples under `RunTests.SolutionDiscovery` (or `@partial` with a `Gaps:` line; the user decides).
6. C2 — `CanExecute` of Clear checked in the `ExclusionSettings.TestSolution` scenarios.
7. Optional: Q6 (exact argument line, move the ignore-message test), C5 (null exclusion entry test). Accepted as is: Q5, Q7, C4, C6, `SolutionFinder`.

## 6. Outcomes (Phase 3, tasks 18–26)

| Finding | Task | Outcome |
|---|---|---|
| Q1 + Q8: F1 guard row could not fail | 18 | `Split` no longer trims; break check (remove `Trim` in `IsFileIncluded`) turned the `" *.cs "` row red; restored |
| Q2: "exclusions win" not through production | 19 | `Exported` uses `FileValidator.IsFileExcluded`; break check (exclude check disabled) turned the `x.g.cs` row red; restored |
| C1: include warning untestable | 20 | `RepomixHandler.IncludeWarning` extracted; step `the Repomix include warning says {}` (`[NL]` = line break, because Gherkin turns `\n` in a cell into a real line break that no step phrase matches); 3 examples |
| Q3: cancel cases did not see the picker | 21 | `the picker was shown` added; unit test asserts the picker call and no error dialog; break check (skip the picker) turned both red; restored |
| Q4 + C3: upward walk, repository root | 22 | New phrase `a project folder with the files {} and the selected folder {}` (not "holding": `{}` would make both phrases ambiguous); 2 examples |
| C2: Clear enabled state | 23 | Step `Clear test solution is enabled/disabled`; break check (`CanClear` always true) turned 2 scenarios red; restored |
| Q6: exact assertions | 24 | Full argument line asserted; ignore message test moved to new `RepomixIgnoreBuilderTests` with the full message |
| C5: null exclusion entry | 25 | `IsFileExcluded_NullEntryNextToPattern_...` added |

Final run: `VecTool.Specs` 139 pass, `UnitTests` 568 pass (3 skipped), `VecTool.Studio.Tests` 277 pass, Export tests 3 + 3 pass. `.doc/rules-overview.md` regenerated.
