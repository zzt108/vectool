# Spec — Avalonia parity S3b: remembered test solution and include filter

Input: `001 S3b.md`. Spec review: `spec-review.md` (R1–R15 applied 2026-12-17, user: "go with your recommendations"; R7 = guard in `RunRepomixAsync`). Facts and decisions S1–S3: `facts.md`. Design decisions 5–7 (user, 2026-12-17: "go with your recommendations"): remembered solution is used without a dialog; include patterns are file-name wildcards; Example Mapping yes.

## 1. Context & Goal

Two follow-ups of S3a, per profile:

1. **Run Tests finds and remembers the test solution.** Today the finder only sees `*.sln` (measured on .NET 10: `Directory.EnumerateFiles(dir, "*.sln")` does not return `AiExporter.slnx`), so Civ6AIExport gets "Solution Not Found"; a solution below the selected folder (e.g. a submodule) can never be picked; nothing is remembered. Goal: `.slnx` is found; 0 or several hits open the file picker; the picked file is stored in the profile and used next time without a dialog while it exists; the Settings tab shows it and can clear it.
2. **Include filter.** A profile gets an optional list of file-name patterns (`*.cs`, `README.md`). Empty = every file, as today. When not empty, a file is exported only if it is not excluded **and** matches at least one pattern. Applies to Convert to MD, the MD half of Git Changes, File Size Summary, Repomix, Repomix Lean and Project Overview. Not to the changes file of Git Changes, the LLM Handoff Pack (own include list), the watched-folder scan (folders only) or the DOCX/PDF exporters (not in Studio, `ProcessFolder` path; `LegacyConfigAdapter` stays include-free).

Out of scope (backlog): per-project test command (Gradle etc.), per-project Repomix options, path patterns in the include list (`src/**/*.cs`), Repomix temp config file for long `--ignore`/`--include` lists, include patterns in presets.

## 2. Affected Files

**Configuration** (`Configuration/VectorStoreConfig/`):
- `VectorStoreConfig.Core.cs` — new `IncludedFiles: List<string>` (null-safe setter like `Presets`) and `TestSolution: string?`; `Clone` copies both. No `SchemaVersion` change: missing fields mean "empty" / "none".
- `VectorStoreConfig.Filtering.cs` — new `IsFileIncluded(string fileName)`: null or blank entries are ignored; no usable entry → `true`; otherwise the same matching as `IsFileExcluded`. The pattern loop of `IsFileExcluded` moves into one private `MatchesAny(IEnumerable<string>, string fileName)` used by both (file name only, `WildcardToRegex`, case-insensitive, `*.` = no extension), so the semantics cannot drift. `RegexOptions.CultureInvariant`: decided in Phase 2 (low risk).
- `IVectorStoreConfig.cs` — add `bool IsFileIncluded(string fileName)` (only implementer: `VectorStoreConfig`).

**Core**:
- `Core/Helpers/Configuration.cs` — `FindSolutionFiles` also collects `*.slnx` at each level (same upward walk). Side effect: `OutputNaming` (`Core/Helpers/OutputNaming.cs:65`) may now find a `.slnx` for its branch-folder fallback; intended.

**Handlers**:
- `Traversal/FileValidator.cs` — `IsFileExcluded(fileName, config)` (`:39`) returns true also when `!config.IsFileIncluded(fileName)`, with a trace log "not in include list". Covers both callers: `FileSystemTraverser.cs:352` and `FileValidator.cs:182` (File Size Summary path).
- `Repomix/RepomixIncludeBuilder.cs` (new) — file-name patterns → Repomix globs (`**/<pattern>`) plus skipped patterns with reasons; shares the accept rules of `RepomixIgnoreBuilder` (its private `Accept`, `:107-130`, becomes `internal` and shared).
- `RepomixHandler.cs` — `BuildRepomixArguments` gains optional `IReadOnlyList<string>? includeGlobs = null` → `--include "<g1>,<g2>"`; new internal `BuildIncludeGlobs(VectorStoreConfig?, RepomixOptions)` (next to `BuildIgnore`): profile `IncludedFiles` become globs only when `options.Include is null`. The handoff always sets `options.Include`, so it never gets the profile list (Repomix unions a `--config` include and the CLI `--include`, measured with 1.8.0). Skipped patterns are logged and shown to the user as a warning. The existing `MaxSafeArgumentLength` check already measures the whole argument line: no change.
- `HandoffPackBuilder.cs` — unchanged; `BuildOverviewAsync` passes no `Include`, so it gets the profile list.

**ViewModels** (`VecTool.Studio.ViewModels/`):
- `ActionsViewModel.cs` — `RunTestsAsync` (`:134-168`): profile name captured once before any dialog; remembered solution read from `_folders.EffectiveConfig` (the `EffectiveConfigGuardTests` source scan forbids `CurrentConfig`; `Clone` copies the field), then discovery, picker for 0 or 2+ hits (start: first hit, else a dummy file name inside the first selected folder, because `PickOpenFileAsync` opens the *parent* of the suggested path, `AvaloniaDialogService.cs:72-76`), save the pick; `SolutionFilters` (`:15-17`) gain `*.slnx`.
- `FolderProfileViewModel.cs` — new `UpdateTestSolutionAsync(string profile, string? path)` over `TrySaveAsync`; `UpdateExclusionsAsync` (`:110`) gains a last parameter `IReadOnlyList<string>? includedFiles = null` (null = unchanged).
- `Seams/ISolutionFinder.cs` — add `bool Exists(string path)`, so the "remembered file still exists" check is testable; `VecTool.Studio/Services/SolutionFinder.cs` implements it with `File.Exists`.
- `Settings/ExclusionSettingsViewModel.cs` — third text `IncludedFilesText` in the dirty/Save/Revert set (`EditCopy`, `RecomputeDirty`, `Load`, `SaveCoreAsync`, also the unsaved-switch save); read-only `TestSolution` + `ClearTestSolutionCommand` (saves at once, not part of Save/Revert). `TestSolution` is filled in `Load` and refreshed on `FolderProfileViewModel.ProfilesChanged` (only that property, never a full `Load`, so pending exclusion edits stay pending); include summary line above the preview ("All files" / "Only: *.cs, *.md").

**Studio** (`VecTool.Studio/`):
- `Views/ExclusionSettingsView.axaml` — "Included files (empty = all)" text box; "Test solution" row with path and "Clear".

**Tests:**
- `VecTool.Specs/Features/RunTests.feature` (new), `Exclusions.feature`, `RepomixExclusions.feature`, `ExclusionSettings.feature` — rules in §5; step classes in `VecTool.Specs/Steps/`: new `RunTestsSteps.cs` (reuses the `ActionsViewModel` wiring of `ConsumerSteps`, not a copy); an include step that runs the real `MDHandler` / `FileSizeSummaryHandler` over a temp tree (the `ConsumerSteps` exporters are fakes).
- `VecTool.Specs/Steps/ConsumerSteps.cs` (`:74`), `VecTool.Studio.Tests/MainWindowViewModelTests.cs:43`, `ActionsViewModelTests.cs:37` — `ISolutionFinder` substitutes; `Exists` defaults to `false`, no change expected, re-run.
- `VecTool.Studio.Tests/FolderProfileViewModelTests.cs` (`:787,804`) — `UpdateExclusionsAsync` callers; compile unchanged thanks to the optional parameter.
- `UnitTests/Handlers/RepomixArgumentsTests.cs` — new optional parameter keeps existing cases green; `--include` cases.
- `VecTool.Studio.Tests/ActionsViewModelTests.cs` — existing Run Tests cases (`:218-290`) adapted to the new flow (remembered value null by default); `RunTests_NoSolution_ShowsError` (`:231`) is replaced (0 hits now opens the picker, "Solution Not Found" disappears); new `Create(out folders)` overload for the profile-switch example.
- `UnitTests` — `VectorStoreConfig` JSON round trip with and without the new fields.

**Docs:** `.doc/USER_GUIDE.md` (include filter, test solution), `.doc/ARCHITECTURE.md` (filter order), `.doc/plans-issues.md` (S3b done, backlog items from §1), `CLAUDE.md` (Studio summary).

## 3. Architecture & Data Flow

### 3.1 Data

```json
"Civ6AIExport": { "FolderPaths": ["C:\\Git\\Civ6"], "Presets": ["dotnet"],
                  "ExcludedFiles": [], "ExcludedFolders": [],
                  "IncludedFiles": ["*.cs", "*.md"],
                  "TestSolution": "C:\\Git\\Civ6\\AiExporter.slnx", "SchemaVersion": 2 }
```

Both fields are optional; an old file loads with `IncludedFiles = []`, `TestSolution = null`. Profiles are read and written with `System.Text.Json` (`VectorStoreConfig.Persistence.cs:82,107`): public get/set properties are enough. Every profile gets `"IncludedFiles": []` and `"TestSolution": null` at the next save; an older VecTool build ignores the fields and drops them on its next save. `EffectiveExclusions.ApplyTo` clones the profile, so both fields reach every consumer without further change.

### 3.2 Run Tests

```
profile = ProfileName                        // captured once, before any dialog
config = _folders.EffectiveConfig
remembered = config.TestSolution             // null or whitespace = none
if remembered set && fileExists(remembered) → run it (no dialog)
else
  hits = FindSolutionFiles(config)            // *.sln + *.slnx, upward walk
  if hits.Count == 1 → run hits[0] (not stored: nothing to remember)
  else picked = PickOpenFile(start: hits[0] ?? Path.Combine(FolderPaths[0], "x.sln"), filters *.sln;*.slnx)
       picked == null → stop (nothing saved, no tests)
       else UpdateTestSolutionAsync(profile, picked); run picked
```

A failed save is reported by `TrySaveAsync` (as for every profile save); the tests still run with the picked file. A stale remembered path (file deleted) is not cleared automatically: the next pick overwrites it. When discovery then finds exactly one hit, the stale value stays; the Settings row shows it and "Clear" removes it (accepted, no extra code). A profile removed during the pick makes `UpdateTestSolutionAsync` return `false`: nothing saved, tests still run. The output Save dialog and `TestRunnerHandler` are unchanged.

### 3.3 Include filter

Per file, in this order: gitignore/`.vtignore` matcher → excluded lists and include list (`FileValidator.IsFileExcluded`) → validity (empty, binary) → Layer 2 marker. Folders are walked as before; the include list never prunes folders. An empty export (nothing matches) behaves as any empty export today.

Repomix: `RepomixIncludeBuilder.Build(patterns)`:
- `*.cs` → `**/*.cs`; `README.md` → `**/README.md`.
- A blank pattern is ignored silently.
- A pattern ending in `.` (`*.` has no Repomix glob), or containing `,` (Repomix splits on commas), `"` (breaks the quoted argument), `/`, `\` (not a file name), `[` or a leading `!` (match nothing in Repomix 1.8.0) → skipped, with a reason.
- Any pattern skipped → the user sees a warning (`ShowMessage`, warning, "Include list not fully applied to Repomix: <reasons>"), the run is not stopped. All skipped → no `--include`: Repomix exports every non-ignored file while the MD export follows the list; the warning says so.
- Repomix `--include` is case-sensitive (measured: `**/readme.md` does not match `README.md`; `[cC][sS]` classes match nothing), the MD export is not. Documented limit (USER_GUIDE).

### 3.4 Settings tab

The include text box behaves like the two extras boxes (one pattern per line, trimmed, blank lines dropped, part of dirty state, Save, Revert). The test solution row is not an edit field: it shows the stored path or "(none)", and "Clear" saves `null` at once through `UpdateTestSolutionAsync`. It does not touch pending exclusion edits, because those live in the Settings view model until Save.

## 4. Edge Cases & Risks

- **Old JSON / null:** missing `IncludedFiles` → `[]` (setter guards null); missing `TestSolution` → `null`. Round trip test.
- **Whitespace and case:** include entries are trimmed on Save; MD export and File Size Summary match case-insensitively (`readme.md` matches `README.md`); Repomix needs the exact case (§3.3). Hand-edited blank or null entries are ignored (`[" "]` counts as empty; `[null]` must not throw).
- **Exclude wins:** `*.g.cs` excluded + `*.cs` included → `x.g.cs` is not exported.
- **Remembered path on another drive or outside the folders:** allowed; the user picked it.
- **Remembered path exists but is not a solution** (renamed file): `dotnet test` fails and reports it, as today with a wrong pick.
- **Profile switched while the picker is open:** `RunTestsAsync` stores `var profile = ProfileName` before the first dialog and passes it to `UpdateTestSolutionAsync`; discovery uses the config read at the start. The output-path suggestion after the dialog keeps using the current name (unchanged behaviour).
- **Concurrency:** all saves go through `FolderProfileViewModel` (single owner of `_all`); the Settings "Clear" and Run Tests saves are UI-thread commands like every other save.
- **Repomix argument length:** include globs are short; the existing 6000-char check already measures the whole argument line. Config-file fallback stays in the backlog.
- **Stale Settings view:** a pick saved by Run Tests while the Settings tab shows that profile is refreshed through `ProfilesChanged` (§2).
- **Handoff:** must not get the profile include list on top of its own; guarded by `options.Include is null` in `BuildIncludeGlobs`, so no future caller with an explicit list can widen it (`RepomixExclusions.HandoffIgnoresIncludeFilter`).
- **Test fixtures and the upward walk:** `FindSolutionFiles` walks to the drive root, so discovery assertions look only at hits inside the fixture root.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (user, 2026-12-17); rule descriptions below approved by the user 2026-12-17. Scenarios in `VecTool.Specs/Features/<Area>.feature` under their `Rule:`. Steps use Shouldly.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `RunTests.SolutionDiscovery` | New | (hits inside the fixture root) folder has `A.sln` → `[A.sln]`; has `A.slnx` → `[A.slnx]`; has `A.sln` + `A.slnx` → both; `.sln` only in a subfolder → none | — | `RunTests.feature` |
| `RunTests.PickerWhenNotUnique` | New | 1 hit → runs it, no picker, nothing stored; 2 hits → picker starts at the first hit; 0 hits → picker starts in the first selected folder (suggested path `<folder>\x.sln`); picker cancelled → no tests, nothing stored | — | `RunTests.feature` |
| `RunTests.RememberedSolution` | New | picked `B.sln` → profile `TestSolution = B.sln`; stored `B.sln` exists → runs `B.sln`, no picker; stored `B.sln` deleted → discovery as usual; stored `" "` → discovery as usual; profile switched during pick → stored in the start profile | — | `RunTests.feature` |
| `Exclusions.IncludeFilter` | New | include `[]`: `a.cs`, `readme.md` → both; `[*.cs]`: `a.cs` yes, `readme.md` no; `[*.cs, README.md]`: `readme.md` yes; `[*.cs]` + exclude `*.g.cs`: `x.g.cs` no; `[*.]`: `Makefile` yes, `a.cs` no; `[" "]`: `a.cs` yes (counts as empty) | — | `Exclusions.feature` |
| `Exclusions.AllConsumersUseEffective` | Changed | MD export and File Size Summary (real traversal on a temp tree) with include `[*.cs]` → only `.cs` files | — | `Exclusions.feature` |
| `RepomixExclusions.IncludeGlobs` | New | `[]` → no `--include`; `[*.cs]` → `--include "**/*.cs"`; `[*.cs, README.md]` → `"**/*.cs,**/README.md"`; `[*.]` → skipped + warning, no `--include`; `[a,b]` → skipped + warning; `[a"b]` → skipped; `[*.cs, *.]` → `--include "**/*.cs"` + warning; `[readme.md]` → `--include "**/readme.md"` (no case folding) | — | `RepomixExclusions.feature` |
| `RepomixExclusions.HandoffIgnoresIncludeFilter` | New | profile include `[*.cs]`, handoff (options carry their own `Include`) → `BuildIncludeGlobs` returns no globs; overview (options without `Include`) → `**/*.cs` | — | `RepomixExclusions.feature` |
| `ExclusionSettings.EditsSelectedProfile` | Changed | include text `"*.cs\n\n *.md "` + Save → `IncludedFiles = [*.cs, *.md]`; Revert restores; include edit makes the tab dirty | — | `ExclusionSettings.feature` |
| `ExclusionSettings.TestSolution` | New | stored `C:\r\a.slnx` → shown; none → "(none)"; Clear → `TestSolution = null`, saved, pending exclusion edits stay pending; Run Tests saves a pick while the tab shows that profile → the row shows the new path without a profile switch | — | `ExclusionSettings.feature` |

Rule descriptions (wording for the user's approval):

```gherkin
Rule: RunTests.SolutionDiscovery
  Run Tests looks for *.sln and *.slnx files in each selected folder, its repository root and every folder above them; it does not look into subfolders.

Rule: RunTests.PickerWhenNotUnique
  With exactly one solution found, Run Tests uses it. With none or several, it asks for the file; cancelling runs nothing.

Rule: RunTests.RememberedSolution
  A solution picked in the dialog is stored in the profile and used without asking while the file exists.

Rule: Exclusions.IncludeFilter
  A profile's include list limits the export to files whose name matches one of its patterns; an empty list includes every file. Exclusions win over the include list.

Rule: RepomixExclusions.IncludeGlobs
  Repomix gets the include list as --include globs; patterns that Repomix cannot express are skipped with a warning.

Rule: RepomixExclusions.HandoffIgnoresIncludeFilter
  The LLM Handoff Pack uses only its own include list; Project Overview uses the profile's include list.

Rule: ExclusionSettings.TestSolution
  The Settings tab shows the profile's stored test solution and can clear it at once.
```

Changed descriptions (R8):

```diff
 Rule: ExclusionSettings.EditsSelectedProfile
-  The Settings tab edits the profile selected in the folder panel; Save stores presets and extras through the profile store, and a failed save keeps the previous values.
+  The Settings tab edits the profile selected in the folder panel; Save stores presets, extras and the include list through the profile store, and a failed save keeps the previous values.
```

`Exclusions.AllConsumersUseEffective` keeps its description; only examples are added.

Plain tests: `UnitTests/Handlers/RepomixArgumentsTests.cs` (`--include` with and without `--ignore`), `VectorStoreConfig` JSON round trip (fields missing, `"TestSolution": null`, `"IncludedFiles": null`, filled), `ActionsViewModelTests` Run Tests cases.

**Guided manual check** (real app, test copy under `%APPDATA%\VecTool\Generated\vt-manual-check\s3b-check`):
1. Test copy: a folder with a tiny NUnit project and `A.slnx` at the root (`dotnet new sln --format slnx`); profile `vt-s3b-check` pointing to it.
2. Run Tests → no picker (1 hit: `A.slnx`), result `.md` written.
3. Add `B.sln` at the root (same project) → Run Tests → picker; pick `B.sln` → result written. Run Tests again → no picker, `B.sln` used. Settings shows `B.sln`; Clear → next Run Tests shows the picker again.
4. Include `*.cs` on the profile → Convert to MD contains only `.cs` files; Repomix export contains only `.cs` files; log shows `--include "**/*.cs"`.
Expected: dialogs as listed, `vectorStoreFolders.json` holds `TestSolution` / `IncludedFiles`, output files as listed. Restore: delete the `vt-s3b-check` profile (with approval).

## 6. Diagrams

```plantuml
@startuml
title Run Tests: solution choice
start
:remembered = profile.TestSolution;
if (remembered set and file exists?) then (yes)
  :solution = remembered;
else (no)
  :hits = FindSolutionFiles (*.sln, *.slnx, upward);
  if (exactly 1 hit?) then (yes)
    :solution = hits[0];
  else (0 or 2+)
    :PickOpenFile (start: first hit or dummy file in first folder);
    if (cancelled?) then (yes)
      stop
    endif
    :UpdateTestSolutionAsync(start profile, picked);
    :solution = picked;
  endif
endif
:Save dialog for result .md;
:dotnet test solution;
stop
@enduml
```

```plantuml
@startuml
title Include filter: where it applies
component "Profile\n(IncludedFiles)" as P
component "EffectiveExclusions.ApplyTo\n(clone keeps IncludedFiles)" as E
component "FileValidator.IsFileExcluded\n(excluded OR not included)" as V
component "Convert to MD" as MD
component "File Size Summary" as FS
component "RepomixIncludeBuilder\n(**/pattern)" as RB
component "Repomix / Lean / Overview" as R
component "Handoff Pack\n(own include list, guard: options.Include set)" as H
P --> E
E --> V
V --> MD
V --> FS
E --> RB : only when\noptions.Include is null
RB --> R
E --> H
H ..> RB : not used
@enduml
```
