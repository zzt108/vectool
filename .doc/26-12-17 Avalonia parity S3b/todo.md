# Todo — Avalonia parity S3b: remembered test solution and include filter

Spec: `spec.md` (R1–R15 applied). Branch: `feature/s3b-test-solution-include-filter` (cut from `feature/s3a-layered-exclusions`, PR #12 not merged yet).
Phase 2 decision: `RegexOptions.CultureInvariant` is added in `MatchesAny` (task 2).
Every task ends green: `dotnet build VecTool.sln` + the named tests. Rule IDs refer to `VecTool.Specs/Features/<Area>.feature`.

## A. Include filter (config → export)

- [x] **1. Config fields.** `VectorStoreConfig.Core.cs`: `IncludedFiles` (null-safe setter) + `TestSolution`; `Clone` copies both; no `SchemaVersion` change.
  - Tests (`UnitTests`): JSON round trip with fields missing, `"TestSolution": null`, `"IncludedFiles": null`, filled; `Clone` keeps both.
  - **Verification:** new round-trip tests green; `EffectiveConfigGuardTests` still green.
- [x] **2. `IsFileIncluded` + shared matcher.** `IVectorStoreConfig.IsFileIncluded`; `VectorStoreConfig.Filtering.cs`: private `MatchesAny` used by `IsFileExcluded` and `IsFileIncluded`, `CultureInvariant`, null/blank entries ignored.
  - Rule `Exclusions.IncludeFilter` (`Exclusions.feature`): scenarios for `[]`, `[*.cs]`, `[*.cs, README.md]`, exclude wins, `[*.]`, `[" "]`; plain test for `[null]` not throwing.
  - **Verification:** scenarios green; existing exclusion tests unchanged and green (no semantics drift).
- [x] **3. Traversal hook.** `FileValidator.IsFileExcluded` returns true when `!config.IsFileIncluded(fileName)` (trace log "not in include list").
  - Rule `Exclusions.AllConsumersUseEffective` (`Exclusions.feature`): new include step running the real `MDHandler` and `FileSizeSummaryHandler` over a temp tree, include `[*.cs]` → only `.cs` files.
  - **Verification:** both examples green; full `UnitTests` green.

## B. Test solution (discovery → remember)

- [x] **4. `.slnx` discovery.** `Core/Helpers/Configuration.cs` `FindSolutionFiles` also collects `*.slnx` (same upward walk).
  - Rule `RunTests.SolutionDiscovery` (new `RunTests.feature` + `Steps/RunTestsSteps.cs`): asserts only hits inside the fixture root (upward walk sees ancestors).
  - **Verification:** `A.sln`, `A.slnx`, both, subfolder-only examples green; `OutputNaming` tests green.
- [x] **5. `ISolutionFinder.Exists`.** Seam method + `SolutionFinder` (`File.Exists`).
  - **Verification:** build green; substitutes in `ConsumerSteps.cs:74`, `MainWindowViewModelTests.cs:43`, `ActionsViewModelTests.cs:37` compile and their tests stay green.
- [x] **6. Profile store methods.** `FolderProfileViewModel.UpdateTestSolutionAsync(profile, path)` over `TrySaveAsync` (returns `false` for a removed profile); `UpdateExclusionsAsync` gets last optional parameter `includedFiles = null` (null = unchanged).
  - Tests (`FolderProfileViewModelTests`): save + reload keeps `TestSolution`; removed profile → `false`, nothing saved; `includedFiles` saved, `null` leaves them unchanged.
  - **Verification:** new tests green; callers at `:787,804` unchanged and green.
- [x] **7. Run Tests flow.** `ActionsViewModel.RunTestsAsync`: profile name captured once, remembered value from `EffectiveConfig`, 1 hit runs, 0 or 2+ hits open the picker (start: first hit, else `<first folder>\x.sln`), save the pick, `*.slnx` in `SolutionFilters`.
  - Rules `RunTests.PickerWhenNotUnique`, `RunTests.RememberedSolution` (`RunTests.feature`, reuse the `ConsumerSteps` wiring); `ActionsViewModelTests`: adapt `:218-290`, replace `RunTests_NoSolution_ShowsError` (`:231`), add `Create(out folders)` overload for the profile-switch example.
  - **Verification:** all examples of both rules green (1 hit, 2 hits, 0 hits, cancel, stored exists/deleted/`" "`, profile switch); `VecTool.Studio.Tests` green.

## C. Repomix

- [x] **8. `RepomixIncludeBuilder`.** New `Handlers/Repomix/RepomixIncludeBuilder.cs`; `RepomixIgnoreBuilder.Accept` becomes `internal` and shared; skip rules per spec §3.3 (trailing `.`, `,`, `"`, `/`, `\`, `[`, leading `!`), blank ignored.
  - Tests (`UnitTests`): glob mapping and every skip reason.
  - **Verification:** new builder tests + existing `RepomixIgnoreBuilder` tests green.
- [x] **9. Repomix wiring + warning.** `RepomixHandler`: `BuildRepomixArguments(..., includeGlobs = null)` → `--include "<g1>,<g2>"`; internal `BuildIncludeGlobs(VectorStoreConfig?, RepomixOptions)` (profile list only when `options.Include is null`); skipped patterns logged and shown with `ShowMessage` warning (run not stopped).
  - Rules `RepomixExclusions.IncludeGlobs`, `RepomixExclusions.HandoffIgnoresIncludeFilter` (`RepomixExclusions.feature`, steps call `BuildIncludeGlobs` like `BuildIgnore`); `UnitTests/Handlers/RepomixArgumentsTests.cs`: `--include` with and without `--ignore`.
  - **Verification:** all examples green (incl. `[readme.md]` no case folding, `[*.cs, *.]` + warning); existing argument tests green.

## D. Settings tab

- [x] **10. Include text box (view model).** `ExclusionSettingsViewModel`: `IncludedFilesText` in `EditCopy`, `RecomputeDirty`, `Load`, `SaveCoreAsync`, unsaved-switch save; include summary line ("All files" / "Only: …").
  - Rule `ExclusionSettings.EditsSelectedProfile` (changed wording approved in spec §5): scenario "include text `*.cs\n\n *.md ` + Save → `[*.cs, *.md]`; Revert; dirty".
  - **Verification:** scenarios green; existing `ExclusionSettings` scenarios green.
- [x] **11. Test solution row (view model).** `TestSolution` property filled in `Load` and refreshed on `ProfilesChanged` (only that property); `ClearTestSolutionCommand` saves `null` at once.
  - Rule `ExclusionSettings.TestSolution` (`ExclusionSettings.feature`): shown / "(none)" / Clear keeps pending edits pending / Run Tests pick refreshes the row.
  - **Verification:** all four examples green.
- [x] **12. View.** `ExclusionSettingsView.axaml`: "Included files (empty = all)" text box, "Test solution" row with path and "Clear".
  - **Verification:** build green; (visual check in the manual check, task 15).

## E. Close

- [x] **13. Rules overview + full run.** Regenerate `.doc/rules-overview.md` (`UPDATE_RULES_OVERVIEW`), `Meta` scenarios green; `dotnet test VecTool.sln` all green.
  - **Verification:** no red test; overview lists the 9 rules of spec §5; `git diff` of the overview is only those rules.
- [x] **14. Docs.** `.doc/USER_GUIDE.md` (include filter, test solution, Repomix case-sensitivity limit), `.doc/ARCHITECTURE.md` (filter order), `.doc/plans-issues.md` (S3b done + backlog items from spec §1), `CLAUDE.md` Studio summary, `facts.md` S2 note (R11), `.doc/CHANGELOG.md`.
  - **Verification:** each file mentions both features; backlog lists the five out-of-scope items.
- [x] **15. Guided manual check (manual, with the user).** Steps 1–4 of spec §5 on a test copy under `%APPDATA%\VecTool\Generated\vt-manual-check\s3b-check`, profile `vt-s3b-check`; I prepare data and `manual-check.md`, the user runs the app.
  - **Verification (task 15):** no picker with only `A.slnx`; picker with `A.slnx` + `B.sln`, pick remembered, Clear brings the picker back; `vectorStoreFolders.json` holds `TestSolution` / `IncludedFiles`; Convert to MD and Repomix contain only `.cs`; log shows `--include "**/*.cs"`.

## F. Phase 4 follow-ups (`review.md`)

- [x] **16. F1: trim include entries at match time.** `VectorStoreConfig.IsFileIncluded` trims each usable entry; rule `Exclusions.IncludeFilter` gets the example `" *.cs "` → `a.cs` exported; overview regenerated.
  - **Verification:** `VecTool.Specs` 134 pass (incl. `Meta`), `UnitTests` 567 pass.
- [x] **17. Backlog: Studio UX polish** (shortcuts, path tooltips, action tooltips) in `.doc/plans-issues.md`.
  - **Verification:** entry present.

## G. Phase 5 follow-ups (`test-quality.md`)

- [x] **18. Q1 + Q8: the F1 guard row must be able to fail.** `IncludeFilterSteps.Split` keeps entries as written (no `Trim`); re-indent the last `Exclusions.IncludeFilter` Examples row.
  - Rule `Exclusions.IncludeFilter` (`Exclusions.feature`).
  - **Verification:** break check: remove `.Select(p => p.Trim())` in `IsFileIncluded` (show the non-empty `git diff`), the `" *.cs "` row goes red; restore, all `Exclusions` scenarios green.
- [x] **19. Q2: "exclusions win" through production.** `IncludeFilterSteps.Exported` = `!FileValidator.IsFileExcluded(file, _config)`.
  - Rule `Exclusions.IncludeFilter`.
  - **Verification:** all 11 rows green; break check: swap the order/combination in `FileValidator.IsFileExcluded` so include overrides exclude, the `x.g.cs not exported` row goes red; restore.
- [x] **20. C1: the Repomix include warning is testable.** Extract `internal static string? IncludeWarning(RepomixIncludeResult)` from `RepomixHandler.RunRepomixAsync` (null when nothing skipped; the "No pattern could be applied" note when no glob is left); `RunRepomixAsync` uses it. New step `Then the Repomix include warning says {}` (reason: the rule promises the warning text); add a `warning` column or two scenarios under `RepomixExclusions.IncludeGlobs`: `*.cs|*.` → warning lists `*.` without the note; `*.` → warning with the note; `*.cs` → no warning.
  - Rule `RepomixExclusions.IncludeGlobs` (`RepomixExclusions.feature`).
  - **Verification:** new examples green; coverage of `IncludeWarning` 100 %; `UnitTests` green.
- [x] **21. Q3: the cancel cases must see the picker.** `RunTests.feature` "A cancelled picker runs nothing and stores nothing" gets `And the picker was shown`; `ActionsViewModelTests.RunTests_PickerCancel_NothingStored` asserts `Received(1).PickOpenFileAsync(...)` and no `MessageType.Error` dialog.
  - Rule `RunTests.PickerWhenNotUnique` (`RunTests.feature`).
  - **Verification:** green; break check: make `ResolveTestSolutionAsync` throw before the picker, both go red; restore.
- [x] **22. Q4 + C3: upward walk and repository root.** New Given that selects a subfolder of the fixture (new phrase, reason: the rule talks about ancestors), e.g. `Given a project folder holding the files {} with the selected folder {}`. Examples under `RunTests.SolutionDiscovery`: `outer/A.sln` + selected `outer/inner` → `A.sln`; `repo/.git/` (folder) + `repo/R.sln` + selected `repo/src` → `R.sln`. `ThenFound` keeps filtering to the fixture root.
  - Rule `RunTests.SolutionDiscovery` (`RunTests.feature`).
  - **Verification:** green; `Configuration.cs:48-49` covered in a coverage run.
- [x] **23. C2: Clear is enabled only with a stored solution.** New step `Then Clear test solution is enabled|disabled` (reason: the button state is the visible part of the rule); add to "A stored test solution is shown" (enabled) and "Without a stored test solution the row says none" (disabled), and after Clear (disabled).
  - Rule `ExclusionSettings.TestSolution` (`ExclusionSettings.feature`).
  - **Verification:** green; `ExclusionSettingsViewModel.cs:144` covered.
- [x] **24. Q6: exact assertions.** `RepomixArgumentsTests.IncludeAndIgnoreGlobs_AppearTogether` asserts the full argument line; move `Build_IgnoreBuilderMessagesAreUnchanged` to the ignore builder's test file (assert the full message).
  - **Verification:** `UnitTests` green.
- [x] **25. C5: null exclusion entry.** `UnitTests` case: `ExcludedFiles = [null, "*.md"]` → `a.md` excluded, `a.cs` not, no throw.
  - **Verification:** `UnitTests` green; `Filtering.cs:57-58` covered.
- [x] **26. Close.** Regenerate `.doc/rules-overview.md`; `dotnet test VecTool.sln` all green; tick the outcomes in `test-quality.md` (new §6 Outcomes).
  - **Verification:** no red test; `Meta` green; overview diff only shows the changed example counts.
