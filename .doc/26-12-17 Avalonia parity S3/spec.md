# Spec — Avalonia parity S3a: layered exclusions and Settings tab

Input: `001 Settings tab.md`. Facts and decisions D1–D5: `facts.md`. Design choice: `roast.md` (idea A, fixes F1–F5 and the fix-check additions). Example Mapping: yes (user, 2026-12-17); open questions 16a–16d answered with the recommendations. Spec review: `spec-review.md` (R1–R12 applied 2026-12-17; user decisions on R2, R3, R4, R7, R12 recorded in §5).

## 1. Context & Goal

Today three exclusion sources live side by side without coordination: the global `App.config` list (one list mixing .NET, Kotlin, Flutter and IDE folders), a per-profile list that is only a snapshot of the global list taken at profile creation, and the project's `.gitignore`/`.vtignore` (gitignore syntax, read by the MD export only). Repomix gets none of the VecTool rules (`Handlers/RepomixHandler.cs:331` TODO).

Goal (S3a): an additive, layered model.

1. **Global**: `App.config`, trimmed to cross-language entries; read-only in the UI (moving it to an editable file is backlog, 16c).
2. **Language presets**: named files in `%APPDATA%\VecTool\presets\<name>.json`, seeded from built-ins shipped with Studio; a profile selects zero or more.
3. **Profile extras**: the existing `ExcludedFiles`/`ExcludedFolders` of the profile, now holding only additions.
4. **Project**: `.gitignore` + `.vtignore` in each selected folder (unchanged, gitignore syntax). `!` only negates lines inside these two files; it cannot un-exclude an entry of layers 1–3, because the lists are applied after the matcher (`FileSystemTraverser.cs:473-486`). Remedy for an unwanted preset entry: untick the preset or edit the preset file.

Effective lists = union of 1–3; layer 4 is applied by the existing matcher as today. Every consumer (all Studio actions including LLM Handoff Pack and Project Overview, and the watched-folder scan) uses the effective lists. A Settings tab edits the selected profile's presets and extras, shows the effective result with its source, and opens/creates the folder's `.vtignore`. A one-time migration turns the old snapshots into extras.

Out of scope (S3b / backlog): include filter, remembered `.sln` for Run Tests, editable global list, per-project Repomix options, the `LegacyConfigAdapter.LoadFromRoot` fallback that reloads `FromAppConfig()` (see §4).

## 2. Affected Files

**Configuration** (`Configuration/`):
- `Exclusion/ExclusionPreset.cs` (new) — record: `Name`, `Version`, `ExcludedFiles`, `ExcludedFolders`, `Markers` (marker file globs for detection).
- `Exclusion/IPresetStore.cs`, `Exclusion/FilePresetStore.cs` (new) — list/load presets from the user folder (read from disk on every call, no cache, F4), seed built-ins, compare versions, update with backup.
- `Exclusion/IEffectiveExclusions.cs`, `Exclusion/EffectiveExclusions.cs` (new) — `Resolve(VectorStoreConfig profile) → EffectiveExclusionSet` (lists, per-entry source, warnings); `ApplyTo(VectorStoreConfig profile) → VectorStoreConfig` (clone with effective lists).
- `Exclusion/PresetDetector.cs` (new) — suggested preset names for a set of folders (root + one level, 16a).
- `VectorStoreConfig/VectorStoreConfig.Core.cs` — add `Presets: List<string>` and `SchemaVersion: int` (missing in JSON = 1); `Clone` copies both (`:74-75`).
- `VectorStoreConfig/ProfileMigration.cs` (new) — v1 → v2: strip global entries, back up the file once.
- `VectorStoreConfig/VectorStoreConfig.Persistence.cs` — `FromAppConfig` stays (global source); new `CreateEmptyProfile()` (no extras, `SchemaVersion` 2).
- `VectorStoreConfig/PerVectorStoreSettings.cs` — delete (second "effective list" engine, fix-check addition).

**Handlers** (`Handlers/`):
- `Repomix/RepomixIgnoreBuilder.cs` (new) — effective lists + `.vtignore` lines → Repomix globs, skipped patterns with reasons.
- `RepomixHandler.cs` — `BuildRepomixArguments` gains an optional `IReadOnlyList<string>? ignoreGlobs = null` and adds `--ignore` (`:303-334`), replacing the TODO at `:331`; `RunRepomixAsync` builds the globs from its `vectorStoreConfig` and `targetDirectory`'s `.vtignore` (only that folder).
- `HandoffPackBuilder.cs` — `:137` and `:167` pass the effective config instead of `null`.
- `IHandoffPackService` seam, `VecTool.Studio/Services/HandoffPackService.cs`, `IHandlerFactory` / `HandlerFactory.cs` — carry the effective config to the builder.

**Unchanged, checked:** `Configuration/VectorStoreConfig/IVectorStoreConfig.cs`, `Configuration/Exclusion/LegacyConfigAdapter.cs`, `FileSizeSummaryHandler` (gets the config, covered by `EffectiveConfig`), `Export.Docx`, `Export.Pdf` (no exclusion code).

**ViewModels** (`VecTool.Studio.ViewModels/`):
- `FolderProfileViewModel.cs` — new `EffectiveConfig` (via `IEffectiveExclusions.ApplyTo(CurrentConfig)`); new `UpdateExclusionsAsync(profile, presets, files, folders)` using the existing save-with-rollback (`TrySaveAsync`); create profile uses `IProfileStore.CreateDefault()` which now returns an empty profile.
- `ActionsViewModel.cs` — the seven uses of `_folders.CurrentConfig` (`:84, 100, 122, 138, 181, 198, 234`) become `_folders.EffectiveConfig`.
- `RecentFiles/WatchedFolderService.cs` — `:115-119` unions `IEffectiveExclusions.Resolve(c).Folders` instead of raw `c.ExcludedFolders`.
- `Settings/ExclusionSettingsViewModel.cs` (new) — presets (checked, suggested, update available), two extras texts, dirty state, Save, Revert, effective preview rows, per-folder `.vtignore` command.
- `Seams/IVtIgnoreFiles.cs` (new) — `PathFor(folder)`, `Exists(folder)`, `Create(folder)`.
- `MainWindowViewModel.cs` — exposes `Settings`.

**Studio** (`VecTool.Studio/`):
- `Presets/dotnet.json`, `kotlin.json`, `flutter.json`, `node.json`, `python.json` (new); `VecTool.Studio.csproj` — `<Content Include="Presets\*.json" CopyToOutputDirectory="PreserveNewest" />`.
- `App.config` — `excludedFiles`/`excludedFolders` trimmed to cross-language entries (language entries move to presets).
- `Services/ProfileStore.cs` — `LoadAll` runs `ProfileMigration` (once, saves if anything changed); `CreateDefault` → `CreateEmptyProfile`.
- `Services/VtIgnoreFiles.cs` (new), `Services/ServiceProviderFactory.cs` (register preset store, resolver, detector, `IVtIgnoreFiles`, settings VM; seed presets at start).
- `Views/ExclusionSettingsView.axaml(.cs)` (new), `MainWindow.axaml` — new tab "Settings" in the `TabControl` (`:59-93`).

**Tests:**
- New project `VecTool.Specs/` (Reqnroll + NUnit, set up from the `test-review` skill templates: `Catalog/`, `Steps/`, `Features/Meta.feature`), references Configuration, Handlers, ViewModels. Feature files listed in §5. `.gitignore`: `*.feature.cs`. Generated `.doc/rules-overview.md`.
- `UnitTests/Configuration/PerVectorStoreSettingsTests.cs` — delete with the class.
- `UnitTests/Handlers/RepomixArgumentsTests.cs` — stays green (new parameter optional); new cases for `--ignore`.
- `VecTool.Studio.Tests/` — `FolderProfileViewModel` and `WatchedFolderService` gain an `IEffectiveExclusions` constructor parameter (`ActionsViewModel`'s constructor is unchanged). Construction sites: `ActionRunnerTests.cs:42`, `ActionsViewModelTests.cs:52`, `MainWindowViewModelTests.cs:41,47`, `RecentFilesViewModelTests.cs:87-88`, `WatchedFolderServiceTests.cs:96-97`. The 6 files that stub `store.CreateDefault()` keep working. Tests use a real `EffectiveExclusions` with a fake `IPresetStore` (an NSubstitute stub of `ApplyTo` would return null).
- `VecTool.sln` — add `VecTool.Specs`.

**Docs:** `CLAUDE.md` (projects list, Example Mapping and Test Review slots), `.doc/USER_GUIDE.md` (layers, presets, `.vtignore`, Repomix differences), `.doc/ARCHITECTURE.md`, `.doc/plans-issues.md` (S3b items, editable global list, `LegacyConfigAdapter` fallback).

## 3. Architecture & Data Flow

### 3.1 Data

Profile JSON (`vectorStoreFolders.json`, same file, two new fields):
```json
"VecTool": { "FolderPaths": ["C:\\Git\\vectool"], "Presets": ["dotnet"],
             "ExcludedFiles": [], "ExcludedFolders": ["old-docs"], "SchemaVersion": 2 }
```
Preset file (`%APPDATA%\VecTool\presets\dotnet.json`):
```json
{ "version": 1, "excludedFiles": ["*.user", "*.vsidx", "*.testlog"],
  "excludedFolders": ["obj", "bin", "x64", "x86", "packages", "TestResults"],
  "markers": ["*.sln", "*.csproj"] }
```
Final lists (R1; today's `App.config:5-6` split up; `*.` leaves the global list, 21a):

| Layer | Folders | Files | Markers |
|---|---|---|---|
| global (`App.config`) | `.git, .idea, .vs, .cr, Logs, tmp, translations` | `.gitignore, license-2.0.txt, license.md, package-lock.json, .aider*, *.log, *.db*` | — |
| dotnet | `obj, bin, x64, x86, packages, TestResults` | `*.vsidx, *.testlog, *.user` | `*.sln, *.csproj` |
| kotlin | `.gradle, build, .kotlin` | — | `build.gradle.kts, build.gradle, settings.gradle.kts` |
| flutter | `.dart_tool, ephemeral, build` | — | `pubspec.yaml` |
| node | `node_modules, dist` | — | `package.json` |
| python | `__pycache__, .venv, venv` | `*.pyc` | `pyproject.toml, requirements.txt` |

`*.` (files without extension) is in no layer by default; profiles whose old snapshot had it keep it as an extra after migration. All presets have `version` 1.

Preset name = file name without extension, case-insensitive; a name with a path separator or `..` (`Path.GetFileName(name) != name`) is rejected with a warning (R10). `Names()` lists every `*.json` in the folder; an unreadable one is listed with a warning. A missing or non-integer `version` counts as 0. Matching semantics of the lists are unchanged (folder name equality, file wildcards, `*.` = no extension; `VectorStoreConfig.Filtering.cs:29-73`).

### 3.2 Components

```csharp
public sealed record EffectiveEntry(string Pattern, string Source); // "global", "preset:dotnet", "profile"
public sealed record EffectiveExclusionSet(
    IReadOnlyList<EffectiveEntry> Files, IReadOnlyList<EffectiveEntry> Folders, IReadOnlyList<string> Warnings);

public interface IEffectiveExclusions
{
    EffectiveExclusionSet Resolve(VectorStoreConfig profile);
    VectorStoreConfig ApplyTo(VectorStoreConfig profile); // clone; lists = effective patterns
}

public interface IPresetStore
{
    IReadOnlyList<string> Names();
    ExclusionPreset? TryLoad(string name, out string? warning);
    void SeedBuiltIns();                          // copy absent files only
    IReadOnlyList<string> UpdatesAvailable();     // built-in version > user version
    void Update(string name);                     // backup <name>.json.bak-<timestamp>, then copy built-in; no user file → seed
}
```

- `EffectiveExclusions` takes the global config (`VectorStoreConfig.FromAppConfig()`, read once per resolve) and `IPresetStore`. Order of entries: global, presets in profile order, profile; first source wins for a duplicate (trim, `OrdinalIgnoreCase`).
- Single seam for consumers (F1): actions read `FolderProfileViewModel.EffectiveConfig`; `WatchedFolderService` calls `Resolve`. No handler sees raw extras. `CurrentConfig` stays raw and is used only by the Settings tab and the profile panel.
- `ProfileMigration.Migrate(Dictionary<string, VectorStoreConfig> all, VectorStoreConfig global) → bool changed`: for each profile with `SchemaVersion < 2`, remove list entries equal (trim, case-insensitive) to a global entry, set `Presets = []`, `SchemaVersion = 2`. `ProfileStore.LoadAll` copies the file to `vectorStoreFolders.json.bak-yyyyMMdd-HHmmss` before the first migrating save. Entries not in the trimmed global list (e.g. old `obj` snapshots, `*.`) stay as extras, so exports never exclude less than before. Profiles whose old snapshot lacked a current global entry (VecTool, AI prompts, LogCtx, Yi: `*.log`, `*.db*`) exclude more after migration: intended (live inheritance), listed in the user guide. `SchemaVersion`'s C# initializer stays 1 (JSON without it = 1); only `CreateEmptyProfile` sets 2.
- `PresetDetector.Suggest(IEnumerable<string> folders, IEnumerable<ExclusionPreset> presets)`: a preset is suggested when any of its `markers` matches a file in a folder's root or one level below. Suggestions are only shown; they never change `Presets` (D5).
- `RepomixIgnoreBuilder.Build(EffectiveExclusionSet-like lists, IEnumerable<string> vtIgnoreLines) → (IReadOnlyList<string> Globs, IReadOnlyList<string> Skipped)`; `RepomixHandler` joins globs with `,` into one `--ignore "<...>"` argument and logs skipped entries. Repomix reads `.gitignore` itself.
- `ExclusionSettingsViewModel` follows `FolderProfileViewModel.SelectedProfile`; it holds an edit copy (presets set, files text, folders text, one pattern per line). `IsDirty` compares with the saved values. `SaveCommand` → `UpdateExclusionsAsync`. `RevertCommand` reloads. On a profile switch with `IsDirty`: `ConfirmAsync("Save changes to '<old>'?")` → Yes saves to the old profile, No discards; then loads the new one (the combo change cannot be vetoed from the VM, so the question is asked after the switch). `OpenVtIgnoreCommand(folder)`: exists → `IFileShellService.OpenFile`; missing → `ConfirmAsync("Create .vtignore in <folder>?")`, Yes → `IVtIgnoreFiles.Create` (header comment only) then open. Preview = `Resolve(edit copy)` rows `Pattern · Kind (file/folder) · Source`, plus warnings; recalculated on a checkbox change and after a 300 ms pause in typing (R6). An extra that is already covered by the global list or a ticked preset is marked "already in <source>" in the preview, and Save drops it from the extras (21d; preset choice stays manual).
- `RunRepomixAsync` reads `.vtignore` from `targetDirectory` only (for handoff/overview that is the git root). The joined `--ignore` argument is logged with its length; above 6000 characters a warning is logged (Windows limit 8191), no fallback in S3a (R9).
- `WatchedFolderService.QueueSnapshot` resolves each profile once per snapshot with presets loaded once per call (cache scoped to that call). `ProfilesChanged` fires only on save, so a preset edited outside the app reaches the watch exclusions at the next save or restart (R6).

### 3.3 SOLID notes

- SRP: resolving (Configuration), storing presets (Configuration), migrating (Configuration), Repomix translation (Handlers), editing (ViewModel) are separate classes.
- DIP: ViewModels depend on `IEffectiveExclusions`, `IPresetStore`, `IVtIgnoreFiles`; Studio wires the file-based implementations.
- OCP: a new language = a new preset file, no code.
- `FolderProfileViewModel` stays the only owner of the in-memory profile dictionary; the Settings VM never calls `IProfileStore.SaveAll` itself (a separate save would be overwritten by the next folder save).

## 4. Edge Cases & Risks

- **Null / empty:** `Presets` null (old JSON) → empty; preset names blank → ignored; extras lines blank or whitespace → dropped; duplicate lines → one entry. Empty everything → global only.
- **Missing or broken preset** (name in profile, file gone or invalid JSON): skipped, warning in `Resolve` (tab + status message at export); the rest applies. Never throws.
- **Preset edited outside the app:** read on each resolve, so the next export sees it. A preset being written while read → invalid JSON → warning for that export only.
- **Seeding:** `%APPDATA%\VecTool\presets` created if missing; a user file is never overwritten except by an explicit Update, which writes `<name>.json.bak` first. Seeding failure (disk) is logged, the app still starts.
- **Unreadable profile file:** `LoadAll` swallows parse errors and returns an empty set (`VectorStoreConfig.Persistence.cs:65-89`); the backup is made before the first save also when the existing file could not be parsed, so a later save cannot destroy it unrecoverably (R8).
- **Migration:** runs once per profile (`SchemaVersion`); backup before the first save; a failed save leaves the file as is and the migrated dictionary in memory (logged; retried next start). Older VecTool builds reading the new JSON ignore `Presets`/`SchemaVersion` and see only extras (fewer exclusions): accepted, OaiUI is gone.
- **Inheritance is live now:** after migration a later `App.config` edit changes every profile (intended; documented in the user guide).
- **Trimmed global list:** language entries leave `App.config`; profiles created after S3a must select a preset to exclude `obj`/`bin`. The tab's suggestion makes that one click. Existing profiles keep them as extras.
- **Repomix differences (documented):** `*.` skipped; `.vtignore` negations, comments, blanks skipped; patterns containing `,` skipped with a warning; Repomix matching may differ in case from the MD export. Profiles with several folders: Repomix runs per folder with that folder's `.vtignore`.
- **Multi-folder profiles** (LogCtx has 3): presets and extras are per profile; `.vtignore` is per folder (one row per folder in the tab).
- **Writing into a repo:** `.vtignore` is created only after confirmation; read-only or network folder → error message, nothing else.
- **Concurrency:** resolve runs on the UI thread for the Settings preview (small files) and on the calling thread for actions; `WatchedFolderService` resolves under its existing gate. No shared mutable state in the resolver.
- **Known, not fixed here:** `LegacyConfigAdapter.LoadFromRoot` (fallback when the gitignore matcher fails) reloads `FromAppConfig()` and ignores the profile and presets → backlog. `MabDotIgnoreAdapter` throws/logs ERROR when no ignore files exist (backlog `plans-issues.md:7`).

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes. This is the first feature using it, so Phase 2 starts with setting up `VecTool.Specs` (Reqnroll, `test-review` templates, `Meta.feature`, generated `.doc/rules-overview.md`). Rule descriptions approved by the user on 2026-12-17; `ExclusionSettings.UnsavedChanges` wording adjusted afterwards (see the note under the table) and re-approved the same day.

| Rule ID | New / Changed | Description | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|---|
| `Exclusions.EffectiveIsUnion` | New | The effective exclusion lists are the union of the global list, the profile's presets and the profile's extras, trimmed and de-duplicated case-insensitively. | global `[.git]`, preset dotnet `[obj, bin]`, extras `[old-docs]` → `[.git, obj, bin, old-docs]` · extras `[OBJ]` + preset `obj` → one entry, source `preset:dotnet` · no presets, no extras → global only · extras `" tmp "` → `tmp` | — | `Exclusions.feature` |
| `Exclusions.BrokenPresetWarns` | New | A preset that is missing or unreadable is skipped and reported as a warning; the rest still applies. | preset `kotlin` with no file → global + extras, warning "Preset 'kotlin' not found." · invalid JSON → skipped, warning names the file | — | `Exclusions.feature` |
| `Exclusions.AllConsumersUseEffective` | New | Every export and the watched-folder scan use the effective lists, never the raw profile lists. | extras `[]`, preset dotnet → Convert to MD receives a config with `obj` in `ExcludedFolders` · watched-folder scan skips `obj` | — | `Exclusions.feature` |
| `Presets.SeedBuiltIns` | New | On start, each built-in preset is copied to the user's preset folder when no file of that name exists; existing files are never overwritten. | no `dotnet.json` → copied · user-edited `dotnet.json` → unchanged | — | `Presets.feature` |
| `Presets.OfferUpdate` | New | A built-in preset with a higher version than the user's file is offered as an update; updating backs up the user's file and replaces it. | user v1, built-in v2 → "update available" · update → `dotnet.json` = built-in v2, `dotnet.json.bak` = old · user v2, built-in v2 → none | — | `Presets.feature` |
| `Presets.DetectionSuggests` | New | Detection marks presets as suggested from marker files in a selected folder's root or one level below; it never changes the saved choice. | `App.csproj` → dotnet · `src/App/App.csproj` → dotnet · `a/b/App.csproj` → none · `build.gradle.kts` → kotlin · `pubspec.yaml` → flutter · `package.json` → node · `pyproject.toml` → python · nothing → none; saved `Presets` unchanged | — | `Presets.feature` |
| `ProfileMigration.StripGlobalEntries` | New | On first load of an unmigrated profile file, entries equal to a global entry are removed from each profile's lists, the original file is backed up, and the file is marked migrated. | global `[obj, bin]`, profile `[obj, Bin, docs]` → extras `[docs]`, `SchemaVersion` 2 · already v2 → no change, no backup · JSON without `SchemaVersion` → treated as 1, migrated · profile with `*.` and global without it → `*.` kept as extra · profile without `*.log`, global `*.log` → effective list contains `*.log` · backup `vectorStoreFolders.json.bak-<timestamp>` exists after a migrating save | — | `ProfileMigration.feature` |
| `ExclusionSettings.EditsSelectedProfile` | New | The Settings tab edits the profile selected in the folder panel; Save stores presets and extras through the profile store, and a failed save keeps the previous values. | select A → A's presets/extras shown · Save → `SaveAll` with new values · `SaveAll` throws → error message, old values kept | — | `ExclusionSettings.feature` |
| `ExclusionSettings.UnsavedChanges` | New | Unsaved edits can be reverted; switching profile with unsaved edits asks whether to save them to the previous profile. | Revert → saved values back · edits on A, switch to B → "Save changes to 'A'?" Yes → A saved, B shown · No → A unchanged, B shown | — | `ExclusionSettings.feature` |
| `ExclusionSettings.EffectivePreview` | New | The preview lists every effective entry with its source (global, preset name, profile). | `obj` → "preset: dotnet" · `.git` → "global" · `old-docs` → "profile" · extras `[obj, old-docs]` with dotnet ticked → `obj` marked "already in preset: dotnet"; after Save extras = `[old-docs]` | — | `ExclusionSettings.feature` |
| `ExclusionSettings.OpenVtIgnore` | New | For a selected folder, the tab opens its `.vtignore`; a missing file is created only after confirmation. | exists → opened · missing + Yes → created with a header comment, opened · missing + No → nothing | — | `ExclusionSettings.feature` |
| `ExclusionSettings.PreviewFilter` | New (added in Phase 3, wording approved by the user 2026-12-17) | The preview can be narrowed by a filter text that must appear in a row's pattern, kind or source (ignoring case); the summary says how many of all entries are shown. | filter "preset" with dotnet ticked → only the preset rows, "2 of 4 entries" · filter "DOCS" → `old-docs` · cleared filter → all rows, "2 entries"; sorting by header is the grid's own (manual) | — | `ExclusionSettings.feature` |
| `RepomixExclusions.FromEffective` | New | Repomix receives the effective lists as ignore globs; patterns it cannot express are skipped with a log line. | folder `obj` → `**/obj/**` · file `*.log` → `**/*.log` · `*.` → skipped · `a,b` → skipped, warning | — | `RepomixExclusions.feature` |
| `RepomixExclusions.FromVtIgnore` | New | Simple `.vtignore` lines are passed to Repomix; negations and lines it cannot express are skipped with a log line. | `docs/` → `**/docs/**` · `/build` → `build/**` · `*.tmp` → `**/*.tmp` · `!keep.md` → skipped · `# x` and blank → ignored | — | `RepomixExclusions.feature` |
| `RepomixExclusions.HandoffUsesEffective` | New | LLM Handoff Pack and Project Overview pass the profile's effective exclusions to Repomix. | handoff with preset dotnet → Repomix arguments contain `**/obj/**` · overview with extras `[old-docs]` → contain `**/old-docs/**` | — | `RepomixExclusions.feature` |

Decisions from the spec review (user, 2026-12-17): `*.` leaves the global list (kept as extra where it was); `!` in `.vtignore` cannot un-exclude list entries (stated in §1); handoff and overview get the effective lists (new rule above); extras covered by a higher layer are marked and dropped on Save; detection and preset update stay in S3a.

Note on `ExclusionSettings.UnsavedChanges`: the approved draft said "switching profile with unsaved edits asks first" (Yes → switch, No → stay). The profile combo lives in the folder panel and its change cannot be vetoed from the Settings VM, so the question becomes "save the edits to the previous profile?" after the switch.

Existing tests: `dotnet test VecTool.sln` stays green except the deleted `PerVectorStoreSettingsTests`; `VecTool.Studio.Tests` updated for the new constructor parameter.

**Guided manual check (with the user):**
- Proves: migration on the real `vectorStoreFolders.json`, preset seeding, the Settings tab (presets, extras, preview, save, `.vtignore` create/open), and that MD and Repomix exports both drop a preset-excluded folder.
- Preparation: back up `%APPDATA%\VecTool\vectorStoreFolders.json` (user approval); generated test project under the Generated folder (memory: use the Generated folder) with `App.csproj`, `obj/x.txt`, `docs-old/y.md`, `src/a.cs`; a test profile `vt-s3-check` pointing at it.
- Expected: backup file `vectorStoreFolders.json.bak-*` exists; existing profiles have `SchemaVersion` 2 and only non-global extras; `presets\` holds 5 files; tab suggests dotnet; after ticking dotnet + extra `docs-old` + Save, both exports contain `src/a.cs` and neither `obj/x.txt` nor `docs-old/y.md`; `.vtignore` created only after Yes; log shows no ERROR for presets.

## 6. Diagrams

Components:

```plantuml
@startuml
package "VecTool.Studio" {
  [ExclusionSettingsView] as View
  [ProfileStore\n(+ migration on load)] as PS
  [Presets/*.json\n(built-ins)] as BI
}
package "VecTool.Studio.ViewModels" {
  [ExclusionSettingsViewModel] as SVM
  [FolderProfileViewModel\nCurrentConfig / EffectiveConfig] as FVM
  [ActionsViewModel] as AVM
  [WatchedFolderService] as WFS
}
package "Configuration" {
  [EffectiveExclusions] as EE
  [FilePresetStore] as PST
  [ProfileMigration] as MIG
  [PresetDetector] as DET
}
package "Handlers" {
  [RepomixHandler\n+ RepomixIgnoreBuilder] as RH
  [MD / FileSize / Handoff / Git] as H
}
database "%APPDATA%\\VecTool" {
  [vectorStoreFolders.json] as JSON
  [presets\\*.json] as PJ
}
View --> SVM
SVM --> FVM : UpdateExclusionsAsync
SVM --> EE : preview
SVM --> DET : suggestions
AVM --> FVM : EffectiveConfig
FVM --> EE : ApplyTo
WFS --> EE : Resolve
EE --> PST
PST --> PJ
PST ..> BI : seed / update
FVM --> PS
PS --> MIG
PS --> JSON
AVM --> RH
AVM --> H
@enduml
```

Export with effective exclusions:

```plantuml
@startuml
actor User
participant "ActionsViewModel" as A
participant "FolderProfileViewModel" as F
participant "EffectiveExclusions" as E
participant "FilePresetStore" as P
participant "RepomixHandler" as R

User -> A : Actions > Export to Repomix
A -> F : EffectiveConfig
F -> E : ApplyTo(profile)
E -> E : global (App.config)
loop each preset in profile.Presets
  E -> P : TryLoad(name)
  alt missing or invalid
    P --> E : null + warning
  else ok
    P --> E : preset lists
  end
end
E -> E : union global, presets, extras
E --> F : clone with effective lists
F --> A : config
A -> R : RunRepomixAsync(folder, out, config)
R -> R : RepomixIgnoreBuilder(lists, .vtignore lines)
R -> R : repomix --ignore "<globs>" ...
R --> A : result (skipped patterns logged)
@enduml
```
