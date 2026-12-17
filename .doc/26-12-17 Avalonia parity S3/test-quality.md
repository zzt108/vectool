# Test quality — Avalonia parity S3a: layered exclusions and Settings tab (Phase 5)

Branch `feature/s3a-layered-exclusions` vs `master` (working tree). Reviewed 2026-12-17 with the `test-review` skill (checklist `process.md` §5, coverage §11). Findings of `review.md` are referred to, not repeated.

## 1. Summary & verdict

**Verdict: the tests are sound (no `[BUG]`, no `[HIGH]` checklist finding); two real gaps remain: R4 (only 2 of 8 consumers of the effective config are pinned) and the `.vtignore` file → Repomix wiring in `RepomixHandler.BuildIgnore` (no test runs it).**

Runs (all green): `VecTool.Specs` 78, `UnitTests` 535 (+3 skipped), `VecTool.Studio.Tests` 251. `.doc/rules-overview.md` is current (guarded by `Meta.OverviewCurrent`, green): overview totals ✅ 19 · ◐ 1 · ❌ 0 (the ◐ is a Meta rule, not this feature's); none of this feature's rules is ❌, `@partial`, `@defect` or `@deprecated`. Every rule of spec §5 plus `ExclusionSettings.PreviewFilter` has ≥ 1 scenario.

## 2. Checklist findings (only failures)

| ID | Sev | Item | Where | Finding | Proposal |
|---|---|---|---|---|---|
| T1 | MED | 1 can it fail | `Exclusions.AllConsumersUseEffective`, `VecTool.Studio.Tests/TestExclusions.Identity()` | Same as `review.md` R4, and worse than it looked: `Identity()` makes `ApplyTo` return the profile itself, so `ActionsViewModelTests` stay green if any action goes back to `CurrentConfig`. The rule says "every export"; the scenarios pin Convert to MD and the watched scan only (2 of 9 consumers; File size, Git changes, Tests, Repomix, Repomix Lean, Handoff, Overview are unpinned). | Scenario Outline over the action names, step "the action {} is run for the profile {}" (needs a fake per exporter/handler; Repomix family can reuse the `IRepomixRunner` fake of `HandoffUsesEffective`). Task for Phase 2. |
| T2 | LOW | 4 exact | `ConsumerSteps.ThenScanned` | `ShouldContain` per name: passes if the scan also skips extra folders or misses none of the listed ones; exact match would also catch a leaked raw list. | Compare as a set with the expected folders plus the global ones (or assert the exact list). |
| T3 | LOW | 4 exact | `SettingsSteps.ThenError` | `Received()` with `Arg.Any<string>()` for title and message: passes for any error dialog. | Assert the message contains the cause ("disk full") or `Received(1)`. |
| T4 | LOW | 2 oracle / 3 name | `RepomixSteps.ThenPassed` | Step "the Repomix run was given the ignore globs" recomputes the globs from the captured config with production `RepomixIgnoreBuilder.Build`; it proves the config reached the runner, not the globs. Real glob building in the handler is not exercised (see C1). | Rename to "…was given the exclusions with ignore globs …", or capture the argument line once `BuildIgnore` is testable (C1). |
| T5 | LOW | 10 vocabulary | `ConsumerSteps`, `PresetSteps`, `RepomixSteps`, `ProfileMigrationSteps` | Four phrases build "a profile" (`a stored profile {} with presets…, no extras, folder… and watched folder…`, `a profile with presets {}, extra files {} and extra folders {}`, `a Repomix profile with presets {} and extra folders {}`, `a stored profile {} with schema version…`). `ConsumerSteps.GivenProfile` ignores its `name` argument (the When's name wins), so a wrong name in the `Given` stays green. No done note lists the new phrases (todo A1–D4). | Merge into one `the profile {} with …` table step or at least use `name` as the store key; add one line to todo "new phrases: …". |
| T6 | LOW | 8 duplicates | `RepomixExclusions.FromVtIgnore` (5 near-identical scenarios), `FromEffective` (folder/file/dot/comma/quote) | Differ only in input and expected globs/skipped. | Scenario Outline with a `skipped` column; `Presets.DetectionSuggests` already does it. Optional. |
| T7 | LOW | 7 change detector | `BuiltInPresetsTests.BuiltInFolder_HoldsExactlyTheFivePresets` | Pins the file set; adding a preset needs a test edit. Intended (spec: five presets, csproj `Content` copy), so **accept**. Also `SourceFolder()` walks up to `VecTool.sln` (layout dependence, item 6): accept, same repo. | none |
| T8 | LOW | 12 declarative | `RepomixSteps.GivenVtIgnore` | Lines are joined with `\|` inside one cell (`"# x\|"`) because a cell cannot hold a line break; readable enough, but the "blank line" case is the trailing `\|`. | Accept, or use a docstring step as `ProfileMigration` does. |
| T9 | LOW | 3 name | `SettingsSteps.ThenNotCreated/ThenNotOpened` | Step takes `{folder}` but ignores it (asserts no call at all, stricter). Harmless, the parameter is misleading. | Drop the parameter from the phrase or use it. |

Passed checks worth noting: temp folders are unique per scenario/test and removed (`PresetContext.Dispose`, `TearDown`, `finally`); no culture, clock or registry dependence (`ProfileFile` gets an injected clock; backup file name asserted as a literal); quoted text cells and `(null)` are used by `TextArg`; no thinking-aloud comments; `Meta` templates are byte-identical copies.

Silent-green probes done by reading: a cell without quotes throws in `TextArg`; the `"a"b"` cell in `FromEffective` parses (scenario is green, so the transformation keeps the inner quote); `ThenStored` reads the same dictionary the fake store returns, so "failed save keeps the previous values" can fail if production forgets the rollback (it asserts `folders "keep"` after a throwing save).

## 3. Coverage

Command (3 runs, results outside the repo):

```powershell
dotnet test <VecTool.Specs | UnitTests/UnitTests.csproj | VecTool.Studio.Tests> --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov
pwsh -File ...\test-review\templates\coverage\Get-CoverageSummary.ps1 -Path <scratchpad>\cov -Base master
```

Totals (merged; no earlier report to compare with, so this is the baseline):

| Assembly | Lines | Branches |
|---|---|---|
| Configuration | 85.4 % (749/877) | 76.9 % (283/368) |
| Handlers | 53.1 % (1179/2222) | 48.7 % (369/758) |
| VecTool.Studio.ViewModels | 89.7 % (1707/1903) | 82.7 % (566/684) |
| Core / RecentFiles / Utils | 69.6 % / 83.3 % / 71.8 % | not changed by this feature |

Changed files: `ExclusionPreset`, `IEffectiveExclusions`, `ProfileMigration`, `ActionRunner` 100 %; `EffectiveExclusions` 100 % lines (branches 76.7 %: null/blank guards), `HandoffPackBuilder` 100 % lines.

### Uncovered ranges that carry a risk

| Location | What the code does | Risk if wrong | Sev | Proposal |
|---|---|---|---|---|
| C1 `Handlers/RepomixHandler.cs:352-366` (`BuildIgnore`), `RunRepomixAsync` 24-294 | Reads `<target>/.vtignore`, builds globs, logs skipped patterns, logs length; `RunRepomixAsync` also warns above 6000 chars | Rule `RepomixExclusions.FromVtIgnore` ("lines are passed to Repomix") is only proven for the builder, not for reading the file or handing the globs to the argument line: a wrong path or a swallowed read gives a Repomix export that includes ignored files, silently. Manual check saw 24 globs but no `.vtignore` content in the Repomix run | HIGH | Make `BuildIgnore` `internal` (InternalsVisibleTo Specs) and add a scenario under `RepomixExclusions.FromVtIgnore`: "a .vtignore file in the target folder is read" (temp folder). The 6000-char warning: accept with reason (log only) or cover with the same seam |
| C2 `ExclusionSettingsViewModel.cs:472-496` (`UpdatePresetAsync`) | Update button: calls `_presets.Update`, shows an error on failure, refreshes the update badges, recalculates the preview | Rule `Presets.OfferUpdate` is proven at store level only; the badge may stay after an update, or an update error may be swallowed | MED | Scenarios under `Presets.OfferUpdate` (or a new rule `ExclusionSettings.UpdatePreset`, wording is the user's): "Update replaces the preset and clears the badge", "A failing update shows an error" |
| C3 `ExclusionSettingsViewModel.cs:384-388` (warnings into `Warnings`), `262-267` (missing preset stays listed) | Shows resolve warnings in the tab; keeps a profile's missing preset visible so it can be unticked | Rule `Exclusions.BrokenPresetWarns` says "reported as a warning"; the tab part is untested, and a missing preset could not be unticked | MED | Scenario under `Exclusions.BrokenPresetWarns` (tab shows the warning and the row) |
| C4 `Configuration/VectorStoreConfig/ProfileFile.cs:50-54` | Migration save fails: logged, in-memory result kept, file migrated again at next start (spec §4) | If it threw instead, the app would not start on a read-only profile file | MED | Scenario under `ProfileMigration.StripGlobalEntries`: "a failing save keeps the migrated profiles in memory" (read-only file in temp folder) |
| C5 `ProfileFile.cs:75-76, 82, 93-94` | Unreadable-file check for a non-object root; `BackUp` with no file | Backup before first save may be skipped for a top-level array file | LOW | Add example "profile file `[]`" to the unparsable-file scenario |
| C6 `FilePresetStore.cs:73-77, 91-95, 126-130, 163-168` | Missing built-in folder (seed, updates), `Update` of a preset with no built-in (throws), top-level non-object JSON → warning | Start-up and Update button on a broken install; the VM's `UpdatePresetAsync` catch (C2) depends on the throw | MED | Unit tests (4 small cases) in `FilePresetStoreTests`; rule-level only for the JSON-array warning (`Exclusions.BrokenPresetWarns` example) |
| C7 `ExclusionSettingsViewModel.cs:460-465` | `.vtignore` create/open fails → error dialog | Silent failure to open the file | LOW | Accept: error dialog + log, same pattern as C2; or one scenario under `ExclusionSettings.OpenVtIgnore` |
| C8 `ExclusionSettingsViewModel.cs:157-162, 177-182, 310-314` | Logged catch blocks of the async chain, typing-pause cancel | Cancelled/failed background tasks logged, not shown | LOW | Accept: error handling of fire-and-forget tasks, guarded by logging; cancel path is the debounce itself |
| C9 `RepomixIgnoreBuilder.cs:66-67, 75-77, 103-104` | Empty patterns (`/`, only slashes, empty entry) skipped | A stray `/` line would emit `**/**` and exclude everything | MED | Two example rows: `.vtignore` line `/` → skipped "empty pattern"; excluded folder `""` ignored |
| C10 `PresetDetector.cs:37-40, 49-51` | Unreadable folder → no markers | None: guard against IO errors | LOW | Accept |
| C11 `ActionsViewModel.cs:126, 162, 216, 238, 244` | User cancels the save dialog / no repo root for four actions | A cancel exporting anyway would write an unwanted file | LOW | Pre-existing pattern, cancel of Convert to MD is pinned; accept |
| C12 `FolderProfileViewModel.cs` (guards at 100, 229, 328, 334, 388, 394, 416, 422, 447, 453), `WatchedFolderService.cs` guards, `MainWindowViewModel.cs:42-68` | Null/unknown selection guards; window title, Exit, About | None for this feature (not changed logic) | LOW | Accept |
| C13 `VectorStoreConfig.Persistence.cs:39-41, 51-53, 102-116` and `VectorStoreConfig.Core.cs:66-76` | Legacy `SaveAll` (swallows errors), file-not-found/legacy-load paths, helpers around `Clone` | Pre-existing code beside the changed lines | LOW | Accept |

### Changed files with no coverage data

| File | Why | Risk | Sev | Proposal |
|---|---|---|---|---|
| `VecTool.Studio/Services/VtIgnoreFiles.cs` | `VecTool.Studio` (Windows/Avalonia) is not referenced by any test project | `Create` must never overwrite (`FileMode.CreateNew`) and write the header; three lines, but it is the one place that writes into the user's project folder | MED | Accept with reason (3 lines, user confirms the creation, `CreateNew` throws instead of overwriting, guided manual check created it once), or move to `Configuration` and add a temp-folder scenario under `ExclusionSettings.OpenVtIgnore` |
| `VecTool.Studio/Services/ProfileStore.cs` | Delegates to `ProfileFile` (covered, except C4/C5) | Low: wiring only | LOW | Accept |
| `VecTool.Studio/Services/ServiceProviderFactory.cs` | DI wiring, `SeedPresets` catch (app must start when seeding fails) | App start-up; covered by manual check, not by a test | LOW | Accept: `MainWindowViewModelTests` build the VM graph; seeding failure is a logged catch |
| `VecTool.Studio/Services/HandoffPackService.cs`, `Views/ExclusionSettingsView.axaml.cs` | Host adapter / view code-behind | Bindings only visible at run time | LOW | Accept: manual check run 1 and 2 (user saw tab, sorting, filter) |
| `IPresetStore.cs`, `Seams/IHandoffPackService.cs`, `Seams/IVtIgnoreFiles.cs` | Interfaces, no executable lines | none | none | none |

## 4. Rules overview vs diff

`.doc/rules-overview.md` regenerated in Phase 4 (I4); `Meta.OverviewCurrent` green. The diff's rules (`Presets`×3, `Exclusions`×3, `ExclusionSettings`×5, `ProfileMigration`×1, `RepomixExclusions`×3 = 15) all appear with ≥ 1 scenario; no ❌, no `@partial`. Open: T1 means `Exclusions.AllConsumersUseEffective` shows ✅ although 7 of 9 consumers are unpinned (rule wording says "every"); consider `@partial` with `Gaps:` until T1 is done (the user decides).

## 5. Recommended follow-ups (become Phase 2 tasks if accepted)

1. **T1 / R4** — outline over all action names (MED).
2. **C1** — `BuildIgnore` seam + `.vtignore` read scenario (HIGH).
3. **C4, C9, C6** — migration save failure, empty-pattern examples, `FilePresetStore` edge unit tests (MED, small).
4. **C2, C3** — Update-preset and warnings-in-tab scenarios (MED; C2 may need a new rule wording from the user).
5. T2–T6, T8, T9 — cheap step clean-ups, optional.
6. Accept with reasons: C5, C7, C8, C10–C13, T7, no-data Studio files (`VtIgnoreFiles` MED accepted unless moved).

## 6. Outcomes (Phase 3, round 2, 2026-12-17)

| Finding | Task | Outcome |
|---|---|---|
| C1 (HIGH) | J1 | Fixed: `BuildIgnore` internal, scenario reads a real `.vtignore`; coverage of `BuildIgnore` 79 % lines (was 0). 6000-char warning accepted (log only). |
| T1 / R4 | J2 | Fixed: Scenario Outline over 8 actions + watched scan; `AllConsumersUseEffective` is complete, no `@partial` needed. |
| C4 | J3 | Fixed: read-only profile file keeps the migrated profiles in memory, file stays schema 1. |
| C9 | J4 | Fixed: `/` line and empty excluded folder. |
| C6 | J5 | Fixed: 4 unit tests in `FilePresetStoreTests`. |
| C3 | J6 | Fixed: the tab shows the warning and keeps the missing preset listed. |
| C2 | J7 | Fixed: new rule `ExclusionSettings.UpdatePreset` (wording approved by the user), 2 scenarios. |
| T2, T3, T4, T9 | J8 | Fixed: exact scan set, error cause asserted, `ThenPassed` renamed, unused `{folder}` dropped. |
| T5, T6, T8 | J9 | Fixed: one `the profiles:` table step (name is the store key, state in `PresetContext.Profiles`); `FromEffective` and `FromVtIgnore` are Scenario Outlines with a `skipped` column; `.vtignore` given as a docstring. Scenario count unchanged (92). |
| C5, C7, C8, C10-C13, T7 | none | Accepted with the reasons above. |

`@partial` question: closed, `Exclusions.AllConsumersUseEffective` is complete after J2.
Final run: `VecTool.Specs` 92, `UnitTests` 539 (+3 skipped), `VecTool.Studio.Tests` 251, Export 3+3, all green; `Meta.OverviewCurrent` green.
