# Todo — Avalonia parity S3a: layered exclusions and Settings tab

Spec: `spec.md`. Branch: `feature/s3a-layered-exclusions` (base `master`). Draft PR: opened in Phase 2 with the feature folder.

Each task: write code → `dotnet build VecTool.sln` → run the named tests → mark `[x]`. Rule tests are Reqnroll scenarios in `VecTool.Specs/Features/<file>.feature`, under the `Rule:` block they check.

## A. Test infrastructure

- [ ] **A1. Set up `VecTool.Specs`** from the `test-review` skill templates (`templates/reqnroll`: csproj, `reqnroll.json`, `Catalog/`, `Steps/`, `Features/Meta.feature`); NUnit 4 + Shouldly + NSubstitute; references `Configuration`, `Handlers`, `VecTool.Studio.ViewModels`; add to `VecTool.sln`; `*.feature.cs` in `.gitignore`. Generate `.doc/rules-overview.md` (`$env:UPDATE_RULES_OVERVIEW=1`).
  - Verification: `dotnet test VecTool.Specs` green (Meta scenarios only); `.doc/rules-overview.md` exists; `dotnet build VecTool.sln` green.
- [ ] **A2. Fill the CLAUDE.md slots** Example Mapping tests and Test Review (project path, filter property names measured with `Reqnroll.NUnit`, one example each).
  - Verification: a filter from the slot selects > 0 tests (Meta).

## B. Configuration layer

- [ ] **B1. `VectorStoreConfig`: `Presets` + `SchemaVersion`** (`VectorStoreConfig.Core.cs`; C# initializer `SchemaVersion = 1`, `Presets = []`; `Clone` copies both; null `Presets` in JSON → empty). `CreateEmptyProfile()` in `VectorStoreConfig.Persistence.cs` (no extras, `SchemaVersion` 2).
  - Verification: `UnitTests` round-trip tests: JSON without the fields → `SchemaVersion` 1, `Presets` empty; `Clone` copies both. Existing `UnitTests` green.
- [ ] **B2. `ExclusionPreset` + `IPresetStore` / `FilePresetStore`** (`Configuration/Exclusion/`): `Names`, `TryLoad` (no cache, missing/invalid → null + warning, name validation R10, missing/non-integer `version` → 0), `SeedBuiltIns`, `UpdatesAvailable`, `Update` (backup `<name>.json.bak-<timestamp>`, no user file → seed). Constructor takes the user folder and the built-in folder (testable with temp dirs).
  - Verification: scenarios for `Presets.SeedBuiltIns`, `Presets.OfferUpdate` in `Presets.feature` green; `UnitTests` for name validation (`..\x`, `a/b`) and invalid JSON.
- [ ] **B3. `IEffectiveExclusions` / `EffectiveExclusions`**: `Resolve` (global from `FromAppConfig()` via an injectable `Func<VectorStoreConfig>`, presets in profile order, extras; trim, `OrdinalIgnoreCase`, first source wins; warnings) and `ApplyTo` (clone with effective lists).
  - Verification: scenarios for `Exclusions.EffectiveIsUnion`, `Exclusions.BrokenPresetWarns` in `Exclusions.feature` green.
- [ ] **B4. `PresetDetector.Suggest`** (markers in root or one level below).
  - Verification: scenarios for `Presets.DetectionSuggests` in `Presets.feature` green (temp folders).
- [ ] **B5. `ProfileMigration.Migrate`** (strip global entries, `Presets = []`, `SchemaVersion` 2, returns `changed`).
  - Verification: scenarios for `ProfileMigration.StripGlobalEntries` in `ProfileMigration.feature` green (all examples except the backup file, which is B6/E3).
- [ ] **B6. Delete `PerVectorStoreSettings`** and `UnitTests/Configuration/PerVectorStoreSettingsTests.cs`.
  - Verification: `grep PerVectorStoreSettings` finds nothing outside `.doc/`; `dotnet test UnitTests/UnitTests.csproj` green.

## C. Repomix

- [ ] **C1. `RepomixIgnoreBuilder.Build`** (`Handlers/Repomix/`): folders → `**/x/**`, files → `**/x`, `*.` skipped, `,` skipped with warning; `.vtignore` lines: `docs/` → `**/docs/**`, `/build` → `build/**`, `*.tmp` → `**/*.tmp`, `!…`/comments/blanks skipped.
  - Verification: scenarios for `RepomixExclusions.FromEffective`, `RepomixExclusions.FromVtIgnore` in `RepomixExclusions.feature` green.
- [ ] **C2. `RepomixHandler`**: `BuildRepomixArguments(..., IReadOnlyList<string>? ignoreGlobs = null)` adds one `--ignore "<a,b>"` (replaces the TODO at `:331`); `RunRepomixAsync` builds globs from its config + `targetDirectory/.vtignore`, logs skipped patterns and the argument length, warns above 6000 chars.
  - Verification: `UnitTests/Handlers/RepomixArgumentsTests.cs` existing cases green; new cases: no globs → no `--ignore`; two globs → `--ignore "**/obj/**,**/*.log"`.
- [ ] **C3. Handoff / Overview pass the effective config**: `HandoffPackBuilder.cs:137, :167` use the config instead of `null`; `IHandoffPackService`, `HandoffPackService`, `IHandlerFactory`/`HandlerFactory` carry it.
  - Verification: scenarios for `RepomixExclusions.HandoffUsesEffective` green (Repomix argument capture via a fake process runner or the argument builder seam); `VecTool.Studio.Tests` green.

## D. ViewModels

- [ ] **D1. `FolderProfileViewModel.EffectiveConfig`** (`IEffectiveExclusions` ctor parameter) and `UpdateExclusionsAsync(profile, presets, files, folders)` via `TrySaveAsync`; create profile uses `CreateDefault()` (now empty). Update construction sites: `ActionRunnerTests.cs:42`, `ActionsViewModelTests.cs:52`, `MainWindowViewModelTests.cs:41,47`, `RecentFilesViewModelTests.cs:87-88`, `WatchedFolderServiceTests.cs:96-97` (real `EffectiveExclusions` + fake `IPresetStore`).
  - Verification: `dotnet test VecTool.Studio.Tests` green.
- [ ] **D2. `ActionsViewModel`**: the seven `_folders.CurrentConfig` uses (`:84, 100, 122, 138, 181, 198, 234`) → `_folders.EffectiveConfig`. `WatchedFolderService` (`:115-119`) unions `Resolve(c).Folders`, presets loaded once per `QueueSnapshot` call.
  - Verification: scenarios for `Exclusions.AllConsumersUseEffective` in `Exclusions.feature` green; `VecTool.Studio.Tests` green.
- [ ] **D3. `IVtIgnoreFiles` seam** (`Seams/`): `PathFor`, `Exists`, `Create`.
  - Verification: builds; used by D4 tests through a fake.
- [ ] **D4. `ExclusionSettingsViewModel`**: follows `SelectedProfile`; edit copy (presets set with checked / suggested / update available, files and folders text); `IsDirty`; `SaveCommand` (drops extras already covered, 21d) → `UpdateExclusionsAsync`; `RevertCommand`; profile switch with `IsDirty` → `ConfirmAsync("Save changes to '<old>'?")`; preview rows `Pattern · Kind · Source` + warnings + "already in <source>", recalculated on checkbox change and after a 300 ms typing pause (injectable delay); `OpenVtIgnoreCommand(folder)`; `UpdatePresetCommand`. `MainWindowViewModel` exposes `Settings`.
  - Verification: scenarios for `ExclusionSettings.EditsSelectedProfile`, `ExclusionSettings.UnsavedChanges`, `ExclusionSettings.EffectivePreview`, `ExclusionSettings.OpenVtIgnore` in `ExclusionSettings.feature` green.

## E. Studio

- [ ] **E1. Built-in presets** `VecTool.Studio/Presets/{dotnet,kotlin,flutter,node,python}.json` (contents = spec §3.1 table, `version` 1); csproj `<Content Include="Presets\*.json" CopyToOutputDirectory="PreserveNewest" />`.
  - Verification: after build, `VecTool.Studio\bin\Debug\net10.0-windows\Presets\` holds 5 files; each parses through `FilePresetStore.TryLoad` (unit test over the source folder).
- [ ] **E2. Trim `App.config`** `excludedFiles`/`excludedFolders` to the global row of spec §3.1.
  - Verification: `UnitTests` green (fix tests that assert the old global list, if any, and note them in the done line).
- [ ] **E3. `ProfileStore`**: `LoadAll` runs `ProfileMigration`, makes `vectorStoreFolders.json.bak-yyyyMMdd-HHmmss` before the first migrating save (also when the file could not be parsed, R8), saves; save failure logged, in-memory result kept. `CreateDefault` → `CreateEmptyProfile`.
  - Verification: `ProfileMigration.StripGlobalEntries` backup examples green (temp folder); `VecTool.Studio.Tests` green.
- [ ] **E4. `VtIgnoreFiles` + DI** (`ServiceProviderFactory`: preset store with `%APPDATA%\VecTool\presets` and `AppContext.BaseDirectory\Presets`, resolver, detector, `IVtIgnoreFiles`, settings VM; `SeedBuiltIns` at start, failure logged).
  - Verification: `MainWindowViewModelTests` / DI smoke test resolves `MainWindowViewModel`; app starts (`dotnet run`, closes without error in log).
- [ ] **E5. `ExclusionSettingsView.axaml`** + "Settings" `TabItem` in `MainWindow.axaml`: preset checkboxes (suggested / update badge + Update button), two multiline text boxes, Save / Revert, preview `DataGrid` (Pattern, Kind, Source), warnings list, one row per profile folder with "Open .vtignore".
  - Verification: build green; tab visible on start (checked in the manual check).

## F. Docs and full run

- [ ] **F1. Docs**: `CLAUDE.md` (projects list with `VecTool.Specs`, Studio summary: Settings tab), `.doc/USER_GUIDE.md` (layers, presets, `.vtignore`, `!` limit, migration adds global entries, Repomix differences), `.doc/ARCHITECTURE.md`, `.doc/plans-issues.md` (S3b items, editable global list, `LegacyConfigAdapter.LoadFromRoot` fallback, Repomix argument length fallback).
  - Verification: every item in spec §2 Docs is touched.
- [ ] **F2. Full test run**: `dotnet test VecTool.sln`; regenerate `.doc/rules-overview.md`.
  - Verification: all green except known timing-sensitive `ShouldPerformWellOnLargeProjects` (rerun once if red); every Rule in spec §5 has ≥ 1 scenario in the overview.

## G. Guided manual check

- [ ] **G1. (manual, with the user)** As spec §5: back up `vectorStoreFolders.json` (approval), test project under the Generated folder (`App.csproj`, `obj/x.txt`, `docs-old/y.md`, `src/a.cs`), profile `vt-s3-check`; write `manual-check.md`.
  - Verification: `vectorStoreFolders.json.bak-*` exists; existing profiles have `SchemaVersion` 2 and only non-global extras; `%APPDATA%\VecTool\presets\` holds 5 files; tab suggests dotnet; after dotnet + extra `docs-old` + Save, MD and Repomix outputs contain `src/a.cs` and neither `obj/x.txt` nor `docs-old/y.md`; `.vtignore` created only after Yes; log has no preset ERROR.
