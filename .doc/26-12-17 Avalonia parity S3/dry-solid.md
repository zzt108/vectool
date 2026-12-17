# DRY and SOLID analysis — Avalonia parity S3a: layered exclusions and Settings tab (Phase 6)

Branch `feature/s3a-layered-exclusions`, production code of the `git diff` against `master` (working tree, uncommitted) plus the code it calls or duplicates. Analysed 2026-12-17. Inputs: `spec.md`, `review.md`, `test-quality.md`.

Abbreviations: DRY = Don't Repeat Yourself, SRP = Single Responsibility Principle, OCP = Open/Closed Principle, LSP = Liskov Substitution Principle, ISP = Interface Segregation Principle, DIP = Dependency Inversion Principle, YAGNI = You Aren't Gonna Need It.

## 1. Summary & verdict

**Verdict: no blocking finding. The structure is sound; two findings are worth a small refactoring before merge (Q1, Q2), the rest are optional.**

- The layering is clean: one resolver (`EffectiveExclusions`) is the only place that knows the three layers, and every export, the watched-folder scan and the Settings preview go through it. No second copy of the union logic exists.
- DIP (Dependency Inversion) is respected where it matters: `IEffectiveExclusions`, `IPresetStore`, `IVtIgnoreFiles`, `IProfileStore`; clock, delay and the global list are injected as delegates. No abstraction with a single user was added without a test or UI reason.
- The real debt is small: the layer names are stringly typed (Q1), `ExclusionSettingsViewModel` carries six jobs in 497 lines (Q2), and a few literals and normalisation rules exist in several places (Q3, Q4).

| ID | Principle | Severity | Where | Short |
|---|---|---|---|---|
| Q1 | DRY (knowledge) | Medium | `EffectiveExclusions`, `ExclusionSettingsViewModel` | Layer names `"global"`, `"preset:"`, `"profile"` are written in one class and parsed in another |
| Q2 | SRP | Medium | `ExclusionSettingsViewModel` (497 lines) | Preview logic, filter, dirty tracking, profile switching, `.vtignore`, preset update in one class |
| Q3 | DRY | Low | 4 files | `".vtignore"` literal and the "read its lines" step |
| Q4 | DRY | Low | 3 files | Pattern normalisation (trim, drop empty, case-insensitive) written three times |
| Q5 | Efficiency / DRY | Low | `FilePresetStore`, `FolderProfileViewModel` | Preset files parsed repeatedly; `Resolve` runs twice per export |
| Q6 | DRY | Nit | `FilePresetStore` | Warning-log pattern and `name + ".json"` path repeated |
| Q7 | Encapsulation | Low | `FolderProfileViewModel.CurrentConfig` | A new action that reads `CurrentConfig` silently skips all presets |

Checked and **not** findings (YAGNI): `ExclusionSettingsViewModel` depends on the concrete `FolderProfileViewModel` (the project's convention, `ActionRunner` does the same, one implementation); `EffectiveExclusions` and `ProfileFile` default to the static `VectorStoreConfig.FromAppConfig` / `LoadAll` (already injectable through a `Func`/path); `RepomixIgnoreBuilder` is one static function with three input kinds, adding a fourth would be one more loop, not a hierarchy; `EffectiveConfig` repeated on seven lines in `ActionsViewModel` is one property read per action, not logic.

## 2. Findings

### Q1 — Layer names are stringly typed (DRY of knowledge, medium)

**Evidence.**
- `EffectiveExclusions.cs:26-54` creates the sources: `"global"`, `$"preset:{name}"`, `"profile"`.
- `ExclusionSettingsViewModel.cs:337` parses `"preset:"` back (`SourceText`), `:376` compares with `"profile"`, `:434-435` filters on `"profile"` to decide what is saved.

The save path (`SaveCoreAsync`) depends on a string equality with a literal in another assembly. A typo or a rename in `EffectiveExclusions` compiles, and the failure is silent: extras would be dropped on Save or kept as duplicates. No test fails on a rename of only one side, because both sides are covered separately.

**Proposed refactoring.** Make the layer a value: `EffectiveEntry(string Pattern, ExclusionLayer Layer, string? PresetName)` with `enum ExclusionLayer { Global, Preset, Profile }`, and a `Source` display property on the record for the UI text. `SaveCoreAsync` then filters `e.Layer == ExclusionLayer.Profile`; `SourceText` disappears.

- Cost: small (one record, one enum, 6 call sites, the `EffectiveExclusions` unit tests and the `EffectivePreview` scenarios adjust their expectations from strings to the display text, which stays the same).
- Benefit: the compiler guards the one rule that protects user data on Save; the display text lives in one place.
- Alternative with less change: three `public const string` in `IEffectiveExclusions.cs`. Cheaper, still stringly typed. Recommended only if the enum is judged too much.

### Q2 — `ExclusionSettingsViewModel` has too many jobs (SRP, medium)

**Evidence.** 497 lines, 7 constructor dependencies plus the delay delegate. Jobs in one class:
1. profile switching with the unsaved-changes question (`SwitchAsync`, `ChainAsync`, `Load`);
2. dirty tracking (`RecomputeDirty`, `EditCopy`);
3. building the preview rows from an edit copy (`RecalculatePreview`, `AddRows`, `SourceText`);
4. filtering the preview (`ApplyPreviewFilter`, `Matches`, `PreviewSummary`);
5. typing debounce (`OnTextEdited`, `DebouncedPreviewAsync`);
6. `.vtignore` and preset update commands (`OpenVtIgnoreAsync`, `UpdatePresetAsync`).

Jobs 3 and 4 are pure functions of (edit copy, resolver result, filter text) but are only reachable through the view model, so their tests need the whole shell (`WhenIdleAsync`, delay stub). The constructor size is the symptom.

**Proposed refactoring.** Extract one pure class `ExclusionPreviewBuilder` (in `VecTool.Studio.ViewModels/Settings/`): `Build(EffectiveExclusionSet set, VectorStoreConfig edit) → (IReadOnlyList<PreviewRow> rows)` and `Filter(rows, text) → rows`. The view model keeps the observable state, the debounce and the commands. Do **not** split the profile switching or the commands: they share `_loadedProfile`, `_loading` and `_pending`, and splitting them would only move the coupling.

```plantuml
@startuml
skinparam componentStyle rectangle
title Before / after: where the preview logic lives
package "Before" {
  [ExclusionSettingsViewModel\n(state, debounce, switching,\npreview rows, filter, commands)] as B
}
package "After" {
  [ExclusionSettingsViewModel\n(state, debounce, switching, commands)] as A
  [ExclusionPreviewBuilder\n(pure: rows + filter)] as P
  A --> P : rows for edit copy
}
@enduml
```

- Cost: small to medium (about 60 lines move; the 15 scenarios stay as they are because they go through the view model; add 3-4 plain NUnit tests for the builder).
- Benefit: the largest class of the feature drops by about 20 percent and the preview rules (covered-extra note, filter match on pattern, kind, source display) get a direct unit test.
- YAGNI check: one user today, but it is an SRP extraction of existing code, not a new abstraction layer, and it removes the need for the shell in the preview tests. Optional; do it together with Q1 because both touch `SourceText`.

### Q3 — `".vtignore"` literal and reading its lines (DRY, low)

**Evidence.** The file name is written in `MabDotIgnoreAdapter.cs:33`, `RepomixHandler.cs:353` (new), `FileSystemTraverser.cs:331` and `VtIgnoreFiles.cs:9` (new). The export reads the file in two different ways: `MabDotIgnoreAdapter` (Markdown export) and `RepomixHandler.BuildIgnore` (`File.ReadAllLines`).

If the name or the lookup rule changes (for example `.vtignore` also in parent folders), four places need to follow, and the Repomix and Markdown exports could drift apart on which folder they read.

**Proposed refactoring.** One constant, `VtIgnore.FileName`, in `Configuration` (or the existing `Constants` project) used by the four places. Reading stays separate: the Markdown export uses a matcher library, Repomix needs raw lines; a shared reader would be an abstraction with two different needs.

- Cost: tiny. Benefit: one rename point; the Studio "create/open" button and the two exports can no longer disagree on the name.

### Q4 — Pattern normalisation written three times (DRY, low)

**Evidence.** "Trim, drop empty, compare case-insensitively" is implemented in `EffectiveExclusions.Layered.Add` (`:77-83`), `ProfileMigration.ToSet` (`:35-36`) and `ExclusionSettingsViewModel.Lines` (`:323-327`), and partly in `RepomixIgnoreBuilder` (`Trim`, `Accept`).

The rule is the same, so a change (for example normalising `\` to `/`) must be made in all three or Save, Migration and Resolve disagree about what "the same entry" is. That is exactly the comparison that decides which extras are dropped.

**Proposed refactoring.** A tiny static helper in `Configuration`, for example `ExclusionPatterns.Normalize(string?) → string?` (null for blank) and `ExclusionPatterns.Comparer`. The three places call it.

- Cost: small. Benefit: one definition of entry identity. Can be done in the same change as Q1.

### Q5 — Preset files are parsed repeatedly; `Resolve` runs twice per export (efficiency, low)

**Evidence.**
- `FilePresetStore.Names()` parses every file only to log a warning, then `FillPresets` calls `SuggestedPresets` (a `TryLoad` per name), `UpdatesAvailable()` (parses built-in and user file per preset). One profile switch parses each preset file about 3 times and logs the same warning 2-3 times.
- `ActionsViewModel` reads `EffectiveConfig` (one `Resolve`), then `ActionRunner.ReportExclusionWarnings` calls `EffectiveWarnings()` (a second `Resolve`) after the run. Spec §3.2 says "no cache", so this is by design, but the second pass can show a different result than the one the export used if a preset file changed in between.

Files are tiny and everything runs on the user's click, so there is no measurable cost. The warning duplication in the log is the only visible effect.

**Proposed refactoring (optional).** Keep "no cache" across calls but pass the already resolved set: `EffectiveConfig` returns the config and the warnings together (for example a small record), and `ActionRunner` reads the warnings from the same resolve. Drop the validity parse in `Names()` (the warning is raised by `TryLoad` anyway).

- Cost: small. Benefit: the warning shown in the status line is the one the export actually used; fewer duplicate log lines. Accept as is if the user prefers the spec's wording.

### Q6 — Small repetition in `FilePresetStore` (DRY, nit)

**Evidence.** `logger.LogWarning("{Warning}", warning)` after a failed load appears three times in `TryLoad` (`:51`, `:59`, `:66`) and once in `Names` (`:36`); `Path.Combine(dir, name + ".json")` appears in `TryLoad`, `UpdatesAvailable`, `Update`.

**Proposed refactoring.** A private `Warn(string)` that logs and returns the text, and a private `PathOf(folder, name)`. Cost: minutes. Benefit: cosmetic. Do only if the file is touched for Q5.

### Q7 — `CurrentConfig` is a pit of failure (encapsulation, low)

**Evidence.** `FolderProfileViewModel.CurrentConfig` still returns the raw profile (extras only). The seven actions use `EffectiveConfig`, and `RecentFilesViewModel.cs:129` uses `CurrentConfig` only for `FolderPaths`, which is correct. But any future action that reads `CurrentConfig.ExcludedFolders` exports without global entries and presets, and no test would notice: the exports of a profile with presets would simply include `obj/` again.

**Proposed refactoring.** Cheapest: rename or document (`/// Raw profile; for exclusions use EffectiveConfig`) and add one architecture-style test that fails when `ActionsViewModel` or `ActionRunner` source references `CurrentConfig` (string scan, in the style of the existing repo-file catalog). More invasive and not recommended now: split into `RawProfile` and `EffectiveConfig` types.

- Cost: tiny for the comment, small for the test. Benefit: protects the one invariant the whole feature exists for.

## 3. Recommended follow-ups

| Order | Finding | Task | Cost |
|---|---|---|---|
| 1 | Q1 + Q4 | `ExclusionLayer` enum on `EffectiveEntry` and one `ExclusionPatterns` normaliser | small |
| 2 | Q2 | Extract `ExclusionPreviewBuilder` from `ExclusionSettingsViewModel` | small-medium |
| 3 | Q3 | `VtIgnore.FileName` constant, four call sites | tiny |
| 4 | Q7 | Comment on `CurrentConfig` and a guard test | tiny |
| 5 | Q5, Q6 | Optional; skip unless the file is touched anyway | small |

None changes behaviour; the existing 75 scenarios, 535 + 251 tests are the safety net for each step. Accepted follow-ups go to `todo.md` (Phase 2, a new section), then Phase 3.

## 4. Outcomes (Phase 3 follow-ups K1–K7, 2026-12-17)

| ID | Outcome | How |
|---|---|---|
| Q1 | fixed | `ExclusionLayer` enum + `EffectiveEntry(Pattern, Layer, PresetName?)`; `Source` text derived; the Save scenarios go red when the profile layer is changed (checked once by hand) |
| Q2 | fixed | `ExclusionPreviewBuilder` (rows, filter, summary) + `PreviewRow` in `Settings/`; ViewModel 497 → 466 lines; 9 new plain tests |
| Q3 | fixed | `VtIgnore.FileName` in `Configuration`; the four call sites use it (the `.vtignore` read is still four small reads, accepted: the readers differ) |
| Q4 | fixed | `ExclusionPatterns.Normalize` + `Comparer`; used by `EffectiveExclusions`, `ProfileMigration`, `ExclusionSettingsViewModel` |
| Q5 | fixed | One `Resolve` per export (`ApplyTo(profile, resolved)`), warnings from that resolve; `Names()` no longer parses files |
| Q6 | fixed | `Warn`, `UserPath`, `BuiltInPath` in `FilePresetStore` |
| Q7 | fixed | Doc comment on `CurrentConfig` + source-scan guard test for `ActionsViewModel` / `ActionRunner` (checked once by hand) |

Final run: `dotnet build VecTool.sln` green; `UnitTests` 545 pass / 3 skipped, `VecTool.Studio.Tests` 264, `VecTool.Specs` 92, Export 3 + 3; `.doc/rules-overview.md` regenerated, `Meta.OverviewCurrent` green.
