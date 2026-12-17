# QA Review — Avalonia parity S3b: remembered test solution and include filter

Date: 2026-12-17 · Branch: `feature/s3b-test-solution-include-filter` · Scope: working tree against `HEAD` (`0c4b13f`, S3b docs commit). The branch is cut from `feature/s3a-layered-exclusions` (PR #12 not merged), so `master..HEAD` also holds S3a; that part was reviewed in S3a and is not repeated here.

## 1. Summary & Verdict

**Ready to commit**, with one Low finding worth a one-line fix (F1) and three UX observations from the manual check for the backlog.

- Build: `dotnet build VecTool.sln` 0 errors, 13 warnings (none in S3b code; `FolderProfileViewModelTests.cs:80` CS8625 is pre-existing).
- Tests (`dotnet test VecTool.sln`): `UnitTests` 567 pass, 3 skipped; `VecTool.Studio.Tests` 277 pass; `VecTool.Specs` 133 pass; `Export.Docx.Tests` 3, `Export.Pdf.Tests` 3 pass. 0 failures.
- Guided manual check: ran in 3 rounds (see `manual-check.md`). Round 1 inconclusive (wrong profile), round 2 proved steps 1–3 and 5–7 from logs and files (include filter in Markdown and Repomix, `--include: 1 globs`, pick saved and run), round 3 proved step 4 (remembered solution, Clear brings the picker back). Closed. Side finding: two Studio instances overwrite each other's profiles (not S3b; backlog entry exists).

## 2. Spec compliance checklist

| Spec item | Status | Evidence |
|---|---|---|
| `IncludedFiles` (null-safe) + `TestSolution`, `Clone` copies both, no `SchemaVersion` change | ✅ | `VectorStoreConfig.Core.cs` |
| `IsFileIncluded` + one shared matcher, `CultureInvariant`, null/blank ignored | ✅ | `VectorStoreConfig.Filtering.cs` (`FirstMatch`, named differently from spec's `MatchesAny`; returns the pattern for the trace log) |
| `IVectorStoreConfig.IsFileIncluded` | ✅ | only implementer `VectorStoreConfig`; `LegacyConfigAdapter` is not an `IVectorStoreConfig` |
| `FindSolutionFiles` collects `*.sln` + `*.slnx`, same upward walk | ✅ | `Core/Helpers/Configuration.cs` |
| `FileValidator.IsFileExcluded` = excluded OR not included, trace "not in include list" | ✅ | `Handlers/Traversal/FileValidator.cs` |
| `RepomixIncludeBuilder` (`**/<pattern>`, skip rules, shared `Accept`) | ✅ | trailing `.`, `"`, `,` via shared `Accept`; `/`, `\`, `[`, leading `!` local; duplicates removed |
| `BuildRepomixArguments(..., includeGlobs)` → `--include "a,b"` | ✅ | `RepomixHandler.cs` |
| `BuildIncludeGlobs`: profile list only when `options.Include is null`; warning via `ShowMessage`, run continues | ✅ | handoff sets `Include` (`HandoffPackBuilder.cs:133`); Lean and Overview pass none |
| Run Tests flow: profile captured once, remembered from `EffectiveConfig`, 1 hit runs, 0/2+ → picker, pick saved | ✅ | `ActionsViewModel.ResolveTestSolutionAsync` |
| `SolutionFilters` gain `*.slnx` | ✅ | |
| `ISolutionFinder.Exists` + `SolutionFinder` (`File.Exists`) | ✅ | |
| `UpdateTestSolutionAsync` over `TrySaveAsync`, `false` for a removed profile; `UpdateExclusionsAsync(..., includedFiles = null)` with rollback | ✅ | `FolderProfileViewModel.cs` |
| Settings: `IncludedFilesText` in dirty/Save/Revert; summary line; `TestSolution` row refreshed on `ProfilesChanged` only; `ClearTestSolutionCommand` saves at once | ✅ | `ExclusionSettingsViewModel.cs`; `ProfilesChanged` fires from `TrySaveAsync` after every successful save |
| View: include box, test solution row with Clear | ✅ | `ExclusionSettingsView.axaml` |
| Rules of §5 (9) with all listed examples | ✅ | `RunTests.feature` (3 rules, 10 scenarios), `Exclusions.feature` (`IncludeFilter` 10 rows, real MD + File Size traversal), `RepomixExclusions.feature`, `ExclusionSettings.feature` (include edit + 4 `TestSolution` scenarios) |
| Plain tests: JSON round trip, `--include` arguments, `ActionsViewModelTests` Run Tests | ✅ | `VectorStoreConfigPersistenceTests.cs`, `RepomixArgumentsTests.cs`, `RepomixIncludeBuilderTests.cs`, `IncludeFilterTests.cs` |
| Docs: USER_GUIDE, ARCHITECTURE, plans-issues, CHANGELOG, CLAUDE.md | ✅ | all mention both features |

## 3. Findings

| ID | Severity | Finding |
|---|---|---|
| F1 | Low | **Include entries are not trimmed at match time.** `IsFileIncluded` skips blank entries but matches the others as written; `RepomixIncludeBuilder` trims. A hand-edited `" *.cs"` in `vectorStoreFolders.json` makes Convert to MD / File Size Summary export nothing, while Repomix exports `**/*.cs`. The Settings tab trims on Save, so only hand edits are affected. Fix: compare against `p.Trim()` in `IsFileIncluded` (one line) plus one example row `" *.cs"` → `a.cs` exported under `Exclusions.IncludeFilter`. |
| F2 | Nit | `IsFileIncluded` builds a filtered list on every call (once per file), and `FirstMatch` rebuilds the regex per pattern per file (pre-existing for exclusions). Not measurable on normal trees; only worth touching if a profiling run ever points here. |
| F3 | Info | `FirstMatch` now skips `null` patterns, so a hand-edited `null` in `ExcludedFiles` is ignored instead of throwing (the exception was swallowed by `FileValidator`'s catch before). Harmless behaviour change, noted for completeness. |

No logic errors, leaks or missing tests found in the S3b code. Event subscriptions added in `ExclusionSettingsViewModel` (`ProfilesChanged` lambda) live as long as `FolderProfileViewModel`, the same pattern as the existing subscriptions.

## 4. Observations from the manual check (not S3b defects)

- **O1 Shortcuts do not fire.** `MainWindow.axaml:25-30` declares `HotKey="Ctrl+T"` etc. on `MenuItem`s inside a closed sub-menu. Likely cause (not verified in a debugger): Avalonia registers a menu item's hot key only while the item is in the visual tree, and sub-menu items are not until the menu opens. Fix idea: `Window.KeyBindings` bound to the same commands. Pre-existing.
- **O2 Long paths are cut off** (test solution row, selected folders): add `ToolTip.Tip` with the full path.
- **O3 Export menu items have no explanation**: a short `ToolTip.Tip` per action.
- **O4 Two Studio instances overwrite each other's profiles**: already in `.doc/plans-issues.md`.

## 5. Recommended follow-ups

1. F1 — **done** 2026-12-17: `IsFileIncluded` trims entries; example row `" *.cs "` → `a.cs` exported under `Exclusions.IncludeFilter`; overview regenerated; `VecTool.Specs` 134 pass, `UnitTests` 567 pass.
2. O1–O3 — **done**: one "Studio UX polish" entry in `.doc/plans-issues.md`.
3. Optional Phase 5 (test review) — the S3b test set is broad; coverage of `ResolveTestSolutionAsync` and `BuildIncludeGlobs` branches would be the main point.

## 6. As-built diagrams

No deviation from the spec diagrams in flow; the as-built versions name the real methods.

```plantuml
@startuml
title Run Tests: solution choice (as built)
start
:profile = ProfileName (captured once);
:config = _folders.EffectiveConfig;
partition ResolveTestSolutionAsync {
  if (config.TestSolution not blank\nand _solutions.Exists(it)?) then (yes)
    :solution = TestSolution;
  else (no)
    :hits = _solutions.Find(config)\n(*.sln + *.slnx, upward walk);
    if (hits.Length == 1?) then (yes)
      :solution = hits[0] (not stored);
    else (0 or 2+)
      :PickOpenFileAsync(start: hits[0]\nor <FolderPaths[0]>\\x.sln);
      if (cancelled?) then (yes)
        stop
      endif
      :_folders.UpdateTestSolutionAsync(profile, picked)\n(result ignored: TrySaveAsync reports failures);
      :solution = picked;
    endif
  endif
}
:PickSaveFileAsync (result .md);
:TestRunnerHandler.RunAsync;
stop
@enduml
```

```plantuml
@startuml
title Include filter: where it applies (as built)
component "VectorStoreConfig\nIncludedFiles" as P
component "EffectiveExclusions.ApplyTo\n(Clone keeps IncludedFiles, TestSolution)" as E
component "VectorStoreConfig.IsFileIncluded\n(FirstMatch shared with IsFileExcluded)" as M
component "FileValidator.IsFileExcluded\n(excluded OR not included)" as V
component "Convert to MD /\nGit Changes MD half" as MD
component "File Size Summary" as FS
component "RepomixHandler.BuildIncludeGlobs\n(only when options.Include is null)" as BI
component "RepomixIncludeBuilder.Build\n(**/pattern, skipped + reasons)" as RB
component "Repomix / Lean / Overview\n--include \"g1,g2\"" as R
component "HandoffPackBuilder\n(options.Include = own list)" as H
P --> E
E --> V
V --> M
V --> MD
V --> FS
E --> BI
BI --> RB
RB --> R
BI ..> R : warning dialog\nwhen patterns skipped
H --> BI : returns no globs
@enduml
```

```plantuml
@startuml
title Settings tab: test solution row refresh
participant "ActionsViewModel" as A
participant "FolderProfileViewModel" as F
participant "ExclusionSettingsViewModel" as S
A -> F : UpdateTestSolutionAsync(profile, picked)
F -> F : TrySaveAsync → SaveAll
F --> S : ProfilesChanged
S -> S : RefreshTestSolution()\n(TestSolution, TestSolutionDisplay,\nClear CanExecute; pending edits untouched)
@enduml
```
