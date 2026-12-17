# Todo — Avalonia parity S3b: remembered test solution and include filter

Spec: `spec.md` (R1–R15 applied). Branch: `feature/s3b-test-solution-include-filter` (cut from `feature/s3a-layered-exclusions`, PR #12 not merged yet).
Phase 2 decision: `RegexOptions.CultureInvariant` is added in `MatchesAny` (task 2).
Every task ends green: `dotnet build VecTool.sln` + the named tests. Rule IDs refer to `VecTool.Specs/Features/<Area>.feature`.

## A. Include filter (config → export)

- [ ] **1. Config fields.** `VectorStoreConfig.Core.cs`: `IncludedFiles` (null-safe setter) + `TestSolution`; `Clone` copies both; no `SchemaVersion` change.
  - Tests (`UnitTests`): JSON round trip with fields missing, `"TestSolution": null`, `"IncludedFiles": null`, filled; `Clone` keeps both.
  - **Verification:** new round-trip tests green; `EffectiveConfigGuardTests` still green.
- [ ] **2. `IsFileIncluded` + shared matcher.** `IVectorStoreConfig.IsFileIncluded`; `VectorStoreConfig.Filtering.cs`: private `MatchesAny` used by `IsFileExcluded` and `IsFileIncluded`, `CultureInvariant`, null/blank entries ignored.
  - Rule `Exclusions.IncludeFilter` (`Exclusions.feature`): scenarios for `[]`, `[*.cs]`, `[*.cs, README.md]`, exclude wins, `[*.]`, `[" "]`; plain test for `[null]` not throwing.
  - **Verification:** scenarios green; existing exclusion tests unchanged and green (no semantics drift).
- [ ] **3. Traversal hook.** `FileValidator.IsFileExcluded` returns true when `!config.IsFileIncluded(fileName)` (trace log "not in include list").
  - Rule `Exclusions.AllConsumersUseEffective` (`Exclusions.feature`): new include step running the real `MDHandler` and `FileSizeSummaryHandler` over a temp tree, include `[*.cs]` → only `.cs` files.
  - **Verification:** both examples green; full `UnitTests` green.

## B. Test solution (discovery → remember)

- [ ] **4. `.slnx` discovery.** `Core/Helpers/Configuration.cs` `FindSolutionFiles` also collects `*.slnx` (same upward walk).
  - Rule `RunTests.SolutionDiscovery` (new `RunTests.feature` + `Steps/RunTestsSteps.cs`): asserts only hits inside the fixture root (upward walk sees ancestors).
  - **Verification:** `A.sln`, `A.slnx`, both, subfolder-only examples green; `OutputNaming` tests green.
- [ ] **5. `ISolutionFinder.Exists`.** Seam method + `SolutionFinder` (`File.Exists`).
  - **Verification:** build green; substitutes in `ConsumerSteps.cs:74`, `MainWindowViewModelTests.cs:43`, `ActionsViewModelTests.cs:37` compile and their tests stay green.
- [ ] **6. Profile store methods.** `FolderProfileViewModel.UpdateTestSolutionAsync(profile, path)` over `TrySaveAsync` (returns `false` for a removed profile); `UpdateExclusionsAsync` gets last optional parameter `includedFiles = null` (null = unchanged).
  - Tests (`FolderProfileViewModelTests`): save + reload keeps `TestSolution`; removed profile → `false`, nothing saved; `includedFiles` saved, `null` leaves them unchanged.
  - **Verification:** new tests green; callers at `:787,804` unchanged and green.
- [ ] **7. Run Tests flow.** `ActionsViewModel.RunTestsAsync`: profile name captured once, remembered value from `EffectiveConfig`, 1 hit runs, 0 or 2+ hits open the picker (start: first hit, else `<first folder>\x.sln`), save the pick, `*.slnx` in `SolutionFilters`.
  - Rules `RunTests.PickerWhenNotUnique`, `RunTests.RememberedSolution` (`RunTests.feature`, reuse the `ConsumerSteps` wiring); `ActionsViewModelTests`: adapt `:218-290`, replace `RunTests_NoSolution_ShowsError` (`:231`), add `Create(out folders)` overload for the profile-switch example.
  - **Verification:** all examples of both rules green (1 hit, 2 hits, 0 hits, cancel, stored exists/deleted/`" "`, profile switch); `VecTool.Studio.Tests` green.

## C. Repomix

- [ ] **8. `RepomixIncludeBuilder`.** New `Handlers/Repomix/RepomixIncludeBuilder.cs`; `RepomixIgnoreBuilder.Accept` becomes `internal` and shared; skip rules per spec §3.3 (trailing `.`, `,`, `"`, `/`, `\`, `[`, leading `!`), blank ignored.
  - Tests (`UnitTests`): glob mapping and every skip reason.
  - **Verification:** new builder tests + existing `RepomixIgnoreBuilder` tests green.
- [ ] **9. Repomix wiring + warning.** `RepomixHandler`: `BuildRepomixArguments(..., includeGlobs = null)` → `--include "<g1>,<g2>"`; internal `BuildIncludeGlobs(VectorStoreConfig?, RepomixOptions)` (profile list only when `options.Include is null`); skipped patterns logged and shown with `ShowMessage` warning (run not stopped).
  - Rules `RepomixExclusions.IncludeGlobs`, `RepomixExclusions.HandoffIgnoresIncludeFilter` (`RepomixExclusions.feature`, steps call `BuildIncludeGlobs` like `BuildIgnore`); `UnitTests/Handlers/RepomixArgumentsTests.cs`: `--include` with and without `--ignore`.
  - **Verification:** all examples green (incl. `[readme.md]` no case folding, `[*.cs, *.]` + warning); existing argument tests green.

## D. Settings tab

- [ ] **10. Include text box (view model).** `ExclusionSettingsViewModel`: `IncludedFilesText` in `EditCopy`, `RecomputeDirty`, `Load`, `SaveCoreAsync`, unsaved-switch save; include summary line ("All files" / "Only: …").
  - Rule `ExclusionSettings.EditsSelectedProfile` (changed wording approved in spec §5): scenario "include text `*.cs\n\n *.md ` + Save → `[*.cs, *.md]`; Revert; dirty".
  - **Verification:** scenarios green; existing `ExclusionSettings` scenarios green.
- [ ] **11. Test solution row (view model).** `TestSolution` property filled in `Load` and refreshed on `ProfilesChanged` (only that property); `ClearTestSolutionCommand` saves `null` at once.
  - Rule `ExclusionSettings.TestSolution` (`ExclusionSettings.feature`): shown / "(none)" / Clear keeps pending edits pending / Run Tests pick refreshes the row.
  - **Verification:** all four examples green.
- [ ] **12. View.** `ExclusionSettingsView.axaml`: "Included files (empty = all)" text box, "Test solution" row with path and "Clear".
  - **Verification:** build green; (visual check in the manual check, task 15).

## E. Close

- [ ] **13. Rules overview + full run.** Regenerate `.doc/rules-overview.md` (`UPDATE_RULES_OVERVIEW`), `Meta` scenarios green; `dotnet test VecTool.sln` all green.
  - **Verification:** no red test; overview lists the 9 rules of spec §5; `git diff` of the overview is only those rules.
- [ ] **14. Docs.** `.doc/USER_GUIDE.md` (include filter, test solution, Repomix case-sensitivity limit), `.doc/ARCHITECTURE.md` (filter order), `.doc/plans-issues.md` (S3b done + backlog items from spec §1), `CLAUDE.md` Studio summary, `facts.md` S2 note (R11), `.doc/CHANGELOG.md`.
  - **Verification:** each file mentions both features; backlog lists the five out-of-scope items.
- [ ] **15. Guided manual check (manual, with the user).** Steps 1–4 of spec §5 on a test copy under `%APPDATA%\VecTool\Generated\vt-manual-check\s3b-check`, profile `vt-s3b-check`; I prepare data and `manual-check.md`, the user runs the app.
  - **Verification:** no picker with only `A.slnx`; picker with `A.slnx` + `B.sln`, pick remembered, Clear brings the picker back; `vectorStoreFolders.json` holds `TestSolution` / `IncludedFiles`; Convert to MD and Repomix contain only `.cs`; log shows `--include "**/*.cs"`.
