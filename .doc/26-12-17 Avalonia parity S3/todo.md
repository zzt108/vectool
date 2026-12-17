# Todo — Avalonia parity S3a: layered exclusions and Settings tab

Spec: `spec.md`. Branch: `feature/s3a-layered-exclusions` (base `master`). Draft PR: opened in Phase 2 with the feature folder.

Each task: write code → `dotnet build VecTool.sln` → run the named tests → mark `[x]`. Rule tests are Reqnroll scenarios in `VecTool.Specs/Features/<file>.feature`, under the `Rule:` block they check.

## A. Test infrastructure

- [x] **A1. Set up `VecTool.Specs`** from the `test-review` skill templates (`templates/reqnroll`: csproj, `reqnroll.json`, `Catalog/`, `Steps/`, `Features/Meta.feature`); NUnit 4 + Shouldly + NSubstitute; references `Configuration`, `Handlers`, `VecTool.Studio.ViewModels`; add to `VecTool.sln`; `*.feature.cs` in `.gitignore`. Generate `.doc/rules-overview.md` (`$env:UPDATE_RULES_OVERVIEW=1`).
  - Verification: `dotnet test VecTool.Specs` green (Meta scenarios only); `.doc/rules-overview.md` exists; `dotnet build VecTool.sln` green.
- [x] **A2. Fill the CLAUDE.md slots** Example Mapping tests and Test Review (project path, filter property names measured with `Reqnroll.NUnit`, one example each).
  - Verification: a filter from the slot selects > 0 tests (Meta).

## B. Configuration layer

- [x] **B1. `VectorStoreConfig`: `Presets` + `SchemaVersion`** (`VectorStoreConfig.Core.cs`; C# initializer `SchemaVersion = 1`, `Presets = []`; `Clone` copies both; null `Presets` in JSON → empty). `CreateEmptyProfile()` in `VectorStoreConfig.Persistence.cs` (no extras, `SchemaVersion` 2).
  - Verification: `UnitTests` round-trip tests: JSON without the fields → `SchemaVersion` 1, `Presets` empty; `Clone` copies both. Existing `UnitTests` green.
- [x] **B2. `ExclusionPreset` + `IPresetStore` / `FilePresetStore`** (`Configuration/Exclusion/`): `Names`, `TryLoad` (no cache, missing/invalid → null + warning, name validation R10, missing/non-integer `version` → 0), `SeedBuiltIns`, `UpdatesAvailable`, `Update` (backup `<name>.json.bak-<timestamp>`, no user file → seed). Constructor takes the user folder and the built-in folder (testable with temp dirs).
  - Verification: scenarios for `Presets.SeedBuiltIns`, `Presets.OfferUpdate` in `Presets.feature` green; `UnitTests` for name validation (`..\x`, `a/b`) and invalid JSON.
- [x] **B3. `IEffectiveExclusions` / `EffectiveExclusions`**: `Resolve` (global from `FromAppConfig()` via an injectable `Func<VectorStoreConfig>`, presets in profile order, extras; trim, `OrdinalIgnoreCase`, first source wins; warnings) and `ApplyTo` (clone with effective lists).
  - Verification: scenarios for `Exclusions.EffectiveIsUnion`, `Exclusions.BrokenPresetWarns` in `Exclusions.feature` green.
- [x] **B4. `PresetDetector.Suggest`** (markers in root or one level below).
  - Verification: scenarios for `Presets.DetectionSuggests` in `Presets.feature` green (temp folders).
- [x] **B5. `ProfileMigration.Migrate`** (strip global entries, `Presets = []`, `SchemaVersion` 2, returns `changed`).
  - Verification: scenarios for `ProfileMigration.StripGlobalEntries` in `ProfileMigration.feature` green (all examples except the backup file, which is B6/E3).
- [x] **B6. Delete `PerVectorStoreSettings`** and `UnitTests/Configuration/PerVectorStoreSettingsTests.cs`.
  - Verification: `grep PerVectorStoreSettings` finds nothing outside `.doc/`; `dotnet test UnitTests/UnitTests.csproj` green.

## C. Repomix

- [x] **C1. `RepomixIgnoreBuilder.Build`** (`Handlers/Repomix/`): folders → `**/x/**`, files → `**/x`, `*.` skipped, `,` skipped with warning; `.vtignore` lines: `docs/` → `**/docs/**`, `/build` → `build/**`, `*.tmp` → `**/*.tmp`, `!…`/comments/blanks skipped.
  - Verification: scenarios for `RepomixExclusions.FromEffective`, `RepomixExclusions.FromVtIgnore` in `RepomixExclusions.feature` green.
- [x] **C2. `RepomixHandler`**: `BuildRepomixArguments(..., IReadOnlyList<string>? ignoreGlobs = null)` adds one `--ignore "<a,b>"` (replaces the TODO at `:331`); `RunRepomixAsync` builds globs from its config + `targetDirectory/.vtignore`, logs skipped patterns and the argument length, warns above 6000 chars.
  - Verification: `UnitTests/Handlers/RepomixArgumentsTests.cs` existing cases green; new cases: no globs → no `--ignore`; two globs → `--ignore "**/obj/**,**/*.log"`.
- [x] **C3. Handoff / Overview pass the effective config**: `HandoffPackBuilder.cs:137, :167` use the config instead of `null`; `IHandoffPackService`, `HandoffPackService`, `IHandlerFactory`/`HandlerFactory` carry it.
  - Done: the config travels as a `VectorStoreConfig config` parameter of `BuildAsync`/`BuildOverviewAsync` (builder, `IHandoffPackService`, `HandoffPackService`), not through `IHandlerFactory`/`HandlerFactory` (they stay unchanged: simpler, the VM already holds the config). `ActionsViewModelTests` expectations updated to `Arg.Any<VectorStoreConfig>()`. Scenario uses a fake `IRepomixRunner` that captures the config.
  - Verification: scenarios for `RepomixExclusions.HandoffUsesEffective` green (Repomix argument capture via a fake process runner or the argument builder seam); `VecTool.Studio.Tests` green.

## D. ViewModels

- [x] **D1. `FolderProfileViewModel.EffectiveConfig`** (`IEffectiveExclusions` ctor parameter) and `UpdateExclusionsAsync(profile, presets, files, folders)` via `TrySaveAsync`; create profile uses `CreateDefault()` (now empty). Update construction sites: `ActionRunnerTests.cs:42`, `ActionsViewModelTests.cs:52`, `MainWindowViewModelTests.cs:41,47`, `RecentFilesViewModelTests.cs:87-88`, `WatchedFolderServiceTests.cs:96-97` (real `EffectiveExclusions` + fake `IPresetStore`).
  - Verification: `dotnet test VecTool.Studio.Tests` green.
- [x] **D2. `ActionsViewModel`**: the seven `_folders.CurrentConfig` uses (`:84, 100, 122, 138, 181, 198, 234`) → `_folders.EffectiveConfig`. `WatchedFolderService` (`:115-119`) unions `Resolve(c).Folders`, presets loaded once per `QueueSnapshot` call.
  - Done: `FolderProfileViewModel.EffectiveExcludedFoldersOfAllProfiles()` feeds the scan; presets are read per profile, not once per call (small files, no `IPresetStore` API change). `ActionsViewModelTests` use an identity resolver (`TestExclusions.Identity()`) because `ApplyTo` clones and those tests compare configs by reference; `InternalsVisibleTo VecTool.Specs` added to the ViewModels csproj for `WhenIdleAsync`.
  - Verification: scenarios for `Exclusions.AllConsumersUseEffective` in `Exclusions.feature` green; `VecTool.Studio.Tests` green.
- [x] **D3. `IVtIgnoreFiles` seam** (`Seams/`): `PathFor`, `Exists`, `Create`.
  - Verification: builds; used by D4 tests through a fake.
- [x] **D4. `ExclusionSettingsViewModel`**: follows `SelectedProfile`; edit copy (presets set with checked / suggested / update available, files and folders text); `IsDirty`; `SaveCommand` (drops extras already covered, 21d) → `UpdateExclusionsAsync`; `RevertCommand`; profile switch with `IsDirty` → `ConfirmAsync("Save changes to '<old>'?")`; preview rows `Pattern · Kind · Source` + warnings + "already in <source>", recalculated on checkbox change and after a 300 ms typing pause (injectable delay); `OpenVtIgnoreCommand(folder)`; `UpdatePresetCommand`. `MainWindowViewModel` exposes `Settings`.
  - Verification: scenarios for `ExclusionSettings.EditsSelectedProfile`, `ExclusionSettings.UnsavedChanges`, `ExclusionSettings.EffectivePreview`, `ExclusionSettings.OpenVtIgnore` in `ExclusionSettings.feature` green.

## E. Studio

- [x] **E1. Built-in presets** `VecTool.Studio/Presets/{dotnet,kotlin,flutter,node,python}.json` (contents = spec §3.1 table, `version` 1); csproj `<Content Include="Presets\*.json" CopyToOutputDirectory="PreserveNewest" />`.
  - Verification: after build, `VecTool.Studio\bin\Debug\net10.0-windows\Presets\` holds 5 files; each parses through `FilePresetStore.TryLoad` (unit test over the source folder).
- [x] **E2. Trim `App.config`** `excludedFiles`/`excludedFolders` to the global row of spec §3.1.
  - Verification: `UnitTests` green (fix tests that assert the old global list, if any, and note them in the done line).
- [x] **E3. `ProfileStore`**: `LoadAll` runs `ProfileMigration`, makes `vectorStoreFolders.json.bak-yyyyMMdd-HHmmss` before the first migrating save (also when the file could not be parsed, R8), saves; save failure logged, in-memory result kept. `CreateDefault` → `CreateEmptyProfile`.
  - Done: the logic lives in `Configuration/VectorStoreConfig/ProfileFile.cs` (testable from `VecTool.Specs`, which cannot reference the Windows-only Studio); `ProfileStore` delegates. The backup is made before the first save after a migration or an unparsable load, not on every save.
  - Verification: `ProfileMigration.StripGlobalEntries` backup examples green (temp folder); `VecTool.Studio.Tests` green.
- [x] **E4. `VtIgnoreFiles` + DI** (`ServiceProviderFactory`: preset store with `%APPDATA%\VecTool\presets` and `AppContext.BaseDirectory\Presets`, resolver, detector, `IVtIgnoreFiles`, settings VM; `SeedBuiltIns` at start, failure logged).
  - Verification: `MainWindowViewModelTests` / DI smoke test resolves `MainWindowViewModel`; app starts (`dotnet run`, closes without error in log).
  - Done: builds, `MainWindowViewModelTests` construct the full ViewModel graph. NOT run: `dotnet run`, because the first start migrates and seeds the user's real `vectorStoreFolders.json` and `%APPDATA%\VecTool\presets`; that start is part of G1, after the backup the user approves.
- [x] **E5. `ExclusionSettingsView.axaml`** + "Settings" `TabItem` in `MainWindow.axaml`: preset checkboxes (suggested / update badge + Update button), two multiline text boxes, Save / Revert, preview `DataGrid` (Pattern, Kind, Source), warnings list, one row per profile folder with "Open .vtignore".
  - Verification: build green; tab visible on start (checked in the manual check).
  - Done: view `Views/ExclusionSettingsView.axaml(.cs)` (compiled bindings), tab "Settings" between Recent Files and Main; row commands (`PresetRowViewModel.UpdateCommand`, `ProjectFolderRow.OpenCommand`) avoid cross-scope bindings.

## F. Docs and full run

- [x] **F1. Docs**: `CLAUDE.md` (projects list with `VecTool.Specs`, Studio summary: Settings tab), `.doc/USER_GUIDE.md` (layers, presets, `.vtignore`, `!` limit, migration adds global entries, Repomix differences), `.doc/ARCHITECTURE.md`, `.doc/plans-issues.md` (S3b items, editable global list, `LegacyConfigAdapter.LoadFromRoot` fallback, Repomix argument length fallback).
  - Verification: every item in spec §2 Docs is touched.
- [x] **F2. Full test run**: `dotnet test VecTool.sln`; regenerate `.doc/rules-overview.md`.
  - Verification: all green except known timing-sensitive `ShouldPerformWellOnLargeProjects` (rerun once if red); every Rule in spec §5 has ≥ 1 scenario in the overview.
  - Done: `UnitTests` 535 pass / 3 skipped, `VecTool.Studio.Tests` 251, `VecTool.Specs` 72, Export tests 3+3, all green; all 14 rules from §5 are in `.doc/rules-overview.md`.

## H. Added during Phase 3 (user request 2026-12-17)

- [x] **H1. Preview: sort by header and filter box.** `ExclusionSettingsViewModel.PreviewFilter` (case-insensitive, matches pattern, kind or source) + `PreviewSummary`; `ExclusionSettingsView.axaml`: filter `TextBox`, `CanUserSortColumns="True"` with `SortMemberPath`.
  - Verification: scenarios for `ExclusionSettings.PreviewFilter` (3, new rule, wording approved 2026-12-17) green. Sorting is the DataGrid's own: checked by the user (`manual-check.md`, run 2).

## G. Guided manual check

- [x] **G1. (manual, with the user)** As spec §5: back up `vectorStoreFolders.json` (approval), test project under the Generated folder (`App.csproj`, `obj/x.txt`, `docs-old/y.md`, `src/a.cs`), profile `vt-s3-check`; write `manual-check.md`.
  - Verification: `vectorStoreFolders.json.bak-*` exists; existing profiles have `SchemaVersion` 2 and only non-global extras; `%APPDATA%\VecTool\presets\` holds 5 files; tab suggests dotnet; after dotnet + extra `docs-old` + Save, MD and Repomix outputs contain `src/a.cs` and neither `obj/x.txt` nor `docs-old/y.md`; `.vtignore` created only after Yes; log has no preset ERROR.

## I. Phase 4 follow-ups (`review.md`, user 2026-12-17: fix R1, R2, R3, R5)

- [x] **I1 (R1). Preset warnings at export.** `FolderProfileViewModel.EffectiveWarnings()` (= `Resolve(CurrentConfig).Warnings`); `ActionRunner.RunAsync` sets `ShellState.StatusText` to `Exclusion warnings: <...>` after a successful action when there are warnings (no modal).
  - Verification: new scenario under `Exclusions.BrokenPresetWarns` ("export with a missing preset shows the warning in the status line") green; `VecTool.Studio.Tests` green.
- [x] **I2 (R2, R3). `RepomixIgnoreBuilder` hardening.** Patterns containing `"` are skipped with a reason; `.vtignore` `foo` → `**/foo` and `**/foo/**`; `/build` → `build` and `build/**`.
  - Verification: example rows in `RepomixExclusions.FromEffective` / `FromVtIgnore` green; `UnitTests` green.
- [x] **I3 (R5).** Dispose the previous typing `CancellationTokenSource` in `ExclusionSettingsViewModel.OnTextEdited`.
  - Verification: `dotnet test VecTool.Specs` green.
- [x] **I4.** Full run `dotnet test VecTool.sln`, regenerate `.doc/rules-overview.md`, update `review.md` outcomes.
  - Done (2026-12-17): `UnitTests` 535 pass / 3 skipped, `VecTool.Studio.Tests` 251, `VecTool.Specs` 78, Export 3+3; overview regenerated. `TestExclusions.Identity()` now also stubs `Resolve` (the runner asks for warnings). The `RepomixExclusions.FromVtIgnore` example `/build` → `build/**` became `build,build/**` (R3).

## J. Phase 5 follow-ups (`test-quality.md`, Phase 2 round 2, 2026-12-17)

Order = risk first. Draft PR: #12 (exists). Items C5, C7, C8, C10–C13, T7 and the no-data Studio files are accepted with the reasons in `test-quality.md` (no task).

- [x] **J1 (C1, HIGH). `.vtignore` read in `RepomixHandler.BuildIgnore` is tested.** `BuildIgnore` becomes `internal`; add `<InternalsVisibleTo Include="VecTool.Specs" />` to `Handlers/VecTool.Handlers.csproj` (next to `UnitTests`). New scenario under `RepomixExclusions.FromVtIgnore`: "a .vtignore file in the target folder is read" (temp folder, real file, globs from config + file asserted). 6000-char warning: accept (log only), note it in the done line. Done: `BuildIgnore` internal, `InternalsVisibleTo VecTool.Specs`, scenario "A .vtignore file in the target folder is read"; new steps "Repomix reads a target folder whose .vtignore contains {} with excluded folder {}" / "the Repomix file-based globs are {}" (real temp folder). 6000-char warning accepted (log only).
  - Verification: scenario green; breaking the path (`.vtignore` → `.vtignorex`) makes it red (checked once by hand, then restored); `dotnet test UnitTests` green.
- [x] **J2 (T1 / R4, MED). `Exclusions.AllConsumersUseEffective` pins every consumer.** Scenario Outline over the action names (Convert to MD, Git changes, File size, Tests, Repomix, Repomix Lean, Handoff, Overview) + watched scan; new step "the action {} is run for the profile {}" with fakes per exporter/handler (Repomix family reuses the `IRepomixRunner` fake of `HandoffUsesEffective`). `TestExclusions.Identity()` is not used by these scenarios (real `EffectiveExclusions`). Record the new step phrase in the done line. Done: outline "Every action receives the preset folders" (8 actions) + watched scan; new step phrase "the action {} is run for the profile {}" replaces the Convert-only phrase; real `EffectiveExclusions`, fakes per exporter/handler/test runner/handoff service capture the `VectorStoreConfig`.
  - Verification: each Outline row asserts the handler received the effective config (not the raw profile); reverting one call site to `CurrentConfig` turns exactly that row red (checked once by hand); `VecTool.Studio.Tests` green.
- [x] **J3 (C4, MED). Migration save failure.** Scenario under `ProfileMigration.StripGlobalEntries`: "a failing save keeps the migrated profiles in memory" (read-only file in a temp folder; clear the attribute in cleanup). Done: scenario added (also asserts the file on disk stays schema 1); new steps "the profile file on disk is read-only", "the loaded profile {} has folders {}"; `PresetContext.Dispose` clears read-only attributes.
  - Verification: scenario green; `ProfileFile` does not throw.
- [x] **J4 (C9, MED). Empty-pattern examples** in `RepomixExclusions.FromVtIgnore` (line `/` → skipped "empty pattern") and `FromEffective` (excluded folder `""` ignored). Done: two scenarios (line `/` skipped "empty pattern"; excluded folder `""` ignored silently); existing steps only.
  - Verification: example rows green (no `**/**` glob emitted).
- [x] **J5 (C6, MED). `FilePresetStore` edge unit tests** in `UnitTests` (`FilePresetStoreTests`): missing built-in folder on seed, missing built-in folder on `UpdatesAvailable`, `Update` of a preset with no built-in (throws), top-level JSON array → null + warning. Done: 4 tests in `FilePresetStoreTests` (19 pass).
  - Verification: 4 tests green.
- [x] **J6 (C3, MED). Warnings and missing preset in the tab.** Scenario under `Exclusions.BrokenPresetWarns`: "the Settings tab shows the warning and keeps the missing preset listed so it can be unticked". Done: scenario added to `Exclusions.BrokenPresetWarns`; new steps "the Settings tab shows the warning {}", "the Settings tab lists the preset {} as checked".
  - Verification: scenario green.
- [x] **J7 (C2, MED). Update-preset button.** Needs the user's wording (see Open question Q1). Scenarios: "Update replaces the preset and clears the badge", "a failing update shows an error". Done (wording approved by the user): `ExclusionSettings.UpdatePreset` rule + 2 scenarios; new steps "the user clicks Update on the preset {}", "the preset {} shows an update badge / shows no update badge", "the user file of the preset {} is read-only".
  - Verification: scenarios green under the agreed rule; `UpdatePresetAsync` lines 472-496 covered.
- [x] **J8 (T2, T3, T4, T9, optional, cheap). Step clean-ups.** `ThenScanned` exact set; `ThenError` asserts the cause; rename `ThenPassed` ("…was given the exclusions with ignore globs…", or capture the argument line using J1's seam); drop the unused `{folder}` from `ThenNotCreated/ThenNotOpened`. Done: `ThenScanned` asserts the exact set (".git,bin,node_modules,obj": the scanner adds `.git` and `node_modules` itself); "an error message is shown mentioning {}" (cause asserted); `ThenPassed` phrase is now "the Repomix run was given exclusions that become the ignore globs {}"; "the .vtignore was not created/opened" without `{folder}`.
  - Verification: `dotnet test VecTool.Specs` green; no phrase left unused (`Meta` steps green).
- [x] **J9 (T5, T6, T8, optional). Step vocabulary merge and outlines.** Merge the four "a profile" phrases into one table step and make `GivenProfile` use `name` as the store key; `FromVtIgnore` / `FromEffective` as Scenario Outlines with a `skipped` column; `GivenVtIgnore` with a docstring (like `ProfileMigration`). Only after J1–J8 so the new scenarios are merged too. Done: one `the profiles:` table step (columns name, presets, files, folders, optional schema, root, watched; `PresetContext.Profiles`) replaces the four "a profile" phrases and the Settings table step; `FromEffective` and `FromVtIgnore` are Outlines (new steps "the Repomix excluded {word} is {}", ".vtignore contains:" docstring, "the Repomix skipped entries are {}"); scenario count 92, unchanged.
  - Verification: scenario count unchanged or lower with the same examples; `dotnet test VecTool.Specs` green.
- [x] **J10. Close-out.** `dotnet test VecTool.sln`, regenerate `.doc/rules-overview.md`, update `test-quality.md` outcomes (and drop the `@partial` question: with J2 done the rule is complete). Done: `dotnet test VecTool.sln` all green (Specs 92, UnitTests 539 + 3 skipped, Studio 251, Export 3+3); overview current; `test-quality.md` section 6 holds the outcomes.
  - Verification: all green except the known timing-sensitive `ShouldPerformWellOnLargeProjects`; `Meta.OverviewCurrent` green; coverage of `RepomixHandler.BuildIgnore` > 0 (re-run the Coverage slot command for `VecTool.Specs`).

## K. Phase 6 follow-ups (`dry-solid.md`, user 2026-12-17: all, Q1–Q7)

No behaviour change; the existing scenarios and tests are the safety net. Order = user-data risk first. Rule IDs: none new (refactoring); new plain NUnit tests go to `UnitTests` / `VecTool.Studio.Tests`.

- [x] **K1 (Q4). One pattern normaliser.** New static `ExclusionPatterns` in `Configuration/Exclusion/` (`Normalize(string?) → string?`, null for blank; `Comparer` = `OrdinalIgnoreCase`). Use it in `EffectiveExclusions.Layered.Add`, `ProfileMigration.ToSet`, `ExclusionSettingsViewModel.Lines`.
  - Verification: new `ExclusionPatternsTests` (trim, blank → null, case-insensitive compare); `UnitTests` and `VecTool.Specs` green.
- [x] **K2 (Q1). Layer as a value.** `enum ExclusionLayer { Global, Preset, Profile }`; `EffectiveEntry(Pattern, Layer, PresetName?)` with a `Source` display property (`global`, `preset: <name>`, `profile`, same text as today). `ExclusionSettingsViewModel`: `SourceText` removed, Save filters `Layer == Profile`, covered-extra check uses `Layer != Profile`.
  - Verification: `EffectiveExclusionsTests` and the `EffectivePreview` / Save scenarios green with unchanged display text; changing the layer of the profile entries in `EffectiveExclusions` turns the Save scenarios red (checked once by hand, then restored).
- [x] **K3 (Q2). Extract `ExclusionPreviewBuilder`.** New pure class in `VecTool.Studio.ViewModels/Settings/` (rows from `EffectiveExclusionSet` + edit copy, covered-extra note, filter match on pattern/kind/source display, summary text). `ExclusionSettingsViewModel` keeps state, debounce, switching and commands, and calls the builder. `PreviewRow` moves with it.
  - Verification: 3–4 new plain tests for the builder (covered extra, filter by pattern/kind/source, summary "3 of 12 entries"); all 15 rules' scenarios green; `ExclusionSettingsViewModel.cs` shorter than before.
- [x] **K4 (Q3). `.vtignore` name constant.** `VtIgnore.FileName` in `Configuration` (or the Constants project, whichever the four call sites already reference); use it in `MabDotIgnoreAdapter`, `RepomixHandler.BuildIgnore`, `FileSystemTraverser`, `VtIgnoreFiles`.
  - Verification: `grep '"\.vtignore"'` in production code finds only the constant; `UnitTests`, `VecTool.Specs` (`FromVtIgnore` file-read scenario) green.
- [x] **K5 (Q7). Guard `CurrentConfig`.** Doc comment on `FolderProfileViewModel.CurrentConfig` ("raw profile, extras only; exports use `EffectiveConfig`"); one test that fails when `ActionsViewModel.cs` or `ActionRunner.cs` source contains `CurrentConfig` (file scan via `Catalog/RepoFiles` style helper).
  - Verification: test green; adding `CurrentConfig` to `ActionsViewModel` turns it red (checked once by hand, then restored).
- [x] **K6 (Q5). One resolve per export, fewer parses.** `FolderProfileViewModel` exposes the resolved result once (config + warnings together, e.g. `EffectiveResult` record); `ActionRunner` takes the warnings from the same resolve the action used. `FilePresetStore.Names()` no longer parses files only for a warning (`TryLoad` raises it). Spec §3.2 "no cache across calls" stays.
  - Verification: `Exclusions.BrokenPresetWarns` scenarios green; new test: a preset file changed between action start and end still reports the warnings of the resolve the export used; broken preset logs its warning once per profile switch (log capture) instead of 2–3 times.
- [x] **K7 (Q6). `FilePresetStore` tidy.** Private `Warn(string)` (log + return) and `PathOf(name)`; replaces the four warning log lines and three `name + ".json"` joins.
  - Verification: `FilePresetStoreTests` (19) green, no behaviour change.
- [x] **K8. Close-out.** `dotnet build VecTool.sln`, `dotnet test VecTool.sln`, regenerate `.doc/rules-overview.md`, update `dry-solid.md` with outcomes per finding (fixed / accepted).
  - Verification: all green except the known timing-sensitive `ShouldPerformWellOnLargeProjects`; `Meta.OverviewCurrent` green.
