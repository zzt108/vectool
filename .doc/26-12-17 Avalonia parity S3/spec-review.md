# Spec review — Avalonia parity S3a (layered exclusions, Settings tab)

Reviewed: `spec.md` against `facts.md` (D1–D5), `roast.md` and the code. Nothing was edited; the diffs below are proposals (rule wording is the user's).

## Summary and verdict

**Verdict: needs changes (small), then ready for Phase 2.** The architecture is sound and the file list is nearly complete. Two things need a decision before Phase 2 (R1, R2 are about the migration and the trimmed global list; R3 is a promise the code does not keep). The rest are wording and test-list gaps.

| # | Sev | One line |
|---|---|---|
| R1 | high | The trimmed global list and the preset contents are not specified; the migration and 3 Rule examples depend on them |
| R2 | high | Union semantics silently ADD global exclusions (`*.`, `*.log`, `*.db*`…) to 4 of 9 live profiles; §4 claims "keep excluding what they excluded before" |
| R3 | high | D3 / §1 "`.vtignore` is the only layer with `!` re-include" is false: lists are applied after the matcher and cannot be undone |
| R4 | medium | Handoff and Project Overview pass `null` config to Repomix; D4 "same effective rules for every export" is not implemented |
| R5 | medium | Constructor and test-site changes are incomplete in §2 (5 test files, `RepomixArgumentsTests`) |
| R6 | medium | `WatchedFolderService.QueueSnapshot` is UI thread; per-resolve disk reads (F4) there and per keystroke in the preview |
| R7 | medium | Migration left D2 wording (strip preset-covered entries) behind; 9 profiles keep ~12 dotnet/flutter lines as extras |
| R8 | low | `SchemaVersion` default and `new VectorStoreConfig()` in tests/consumers |
| R9 | low | Repomix: the `--ignore` is per `targetDirectory` but handoff/overview run on the git root, not a profile folder |
| R10 | low | Preset edge cases: name validation (path traversal), duplicate `.bak`, `Update` of a missing user file |
| R11 | low | Open question list: §5 has none open, but three real ones exist (R2, R3, R4) |
| R12 | low | Simplicity: `PresetDetector` + update/`.bak` flow could be S3b |

## Findings

### R1 (high) — trimmed global list and preset contents are undefined
`App.config:5-6` today: files `.gitignore, license-2.0.txt, license.md, package-lock.json, .aider*, *.db*, *.log, *.vsidx, *.testlog, *.`; folders `.dart_tool, ephemeral, x64, x86, packages, obj, bin, build, tmp, .gradle, translations, .git, .vs, .cr, .idea, Logs`. §1/§2 say only "trimmed to cross-language entries". Migration (`strip entries equal to a global entry`) and every example (`global [.git]`, `[obj, bin]`) depend on the exact list. The §3.1 dotnet example (`*.vsidx`, `*.testlog`, `x64`, `x86`, `packages`) also moves entries that are in the global list today.
Proposal: add a table to §2/§3.1 with the final global list and the five preset files. Suggested split: global = `.git, .idea, .vs, .cr, Logs, tmp, translations` + `.gitignore, license-2.0.txt, license.md, package-lock.json, .aider*, *.log, *.db*`; dotnet = `obj, bin, x64, x86, packages, TestResults` + `*.vsidx, *.testlog, *.user`; flutter = `.dart_tool, ephemeral, build`; kotlin = `.gradle, build`. Decide where `*.` (no extension) and `build` go (see R2).

### R2 (high) — migration adds exclusions to existing profiles
Live data (`%APPDATA%\VecTool\vectorStoreFolders.json`, 9 profiles): VecTool, AI prompts, LogCtx, Yi have only 5 file patterns (no `*.db*, *.log, *.vsidx, *.testlog, *.`); Timers-Kotlin lacks `*.`. After migration they inherit the live global list, so e.g. VecTool and AI prompts start excluding extensionless files (`LICENSE`, `Dockerfile`, `Makefile`) if `*.` stays global, plus `*.log`. §4 says "exports keep excluding what they excluded before"; it is only a superset, not equal. Also `VecTool` has `LogCtx` as an excluded folder and `AI prompts` has `flutter/ephemeral` (a path, never matches name equality today): both survive as extras, harmless but visible.
Proposal: (a) move `*.` out of global into no preset (or keep it a per-profile extra) and re-word, or (b) accept and state it. Recommendation: (b) for `*.log, *.db*` (the old snapshots were stale, D-layered model intends it), (a) for `*.`.
```diff
-Entries not in the trimmed global list (e.g. old `obj` snapshots) stay as extras, so exports keep excluding what they excluded before.
+Entries not in the trimmed global list stay as extras, so exports never exclude less than before. Profiles whose old snapshot lacked a current global entry (VecTool, AI prompts, LogCtx, Yi: `*.db*, *.log, *.vsidx, *.testlog`) exclude MORE after migration; this is intended and listed in the user guide.
```
Add an example to `ProfileMigration.StripGlobalEntries`: "profile without `*.log` + global `*.log` → effective list contains `*.log` after migration".

### R3 (high) — `!` re-include does not work against the lists
`FileSystemTraverser.cs:473-486`: Layer 1 (matcher) returns false when ignored; then Layer 2 excludes by name; there is no path where `.vtignore` `!obj` can un-exclude a list entry. D3 and §1 ("the only layer with `!` re-include") imply a user can un-exclude a global/preset entry in `.vtignore`; they cannot (roast E already found the same fact). `!` only negates within `.gitignore`/`.vtignore` itself.
Proposal: state it, or implement (large, out of scope). Recommendation: state it; the user's remedy for an unwanted preset entry is to untick the preset or edit the preset file.
```diff
-4. **Project**: `.gitignore` + `.vtignore` in each selected folder (unchanged, gitignore syntax; the only layer with `!` re-include, D3).
+4. **Project**: `.gitignore` + `.vtignore` in each selected folder (unchanged, gitignore syntax). `!` only negates lines inside these two files; it cannot un-exclude an entry of layers 1–3 (the lists are applied after the matcher).
```
Also fix D3 wording in `facts.md` after the user agrees.

### R4 (medium) — Handoff / Project Overview ignore the effective lists
`HandoffPackBuilder.cs:137,167` call `RunRepomixAsync(repoRoot, outputPath, null, options, ct)`: config `null`, root = git root. Convert-to-MD, Git changes, File size, Tests get `EffectiveConfig` (`ActionsViewModel:84-234`), but handoff/overview/Repomix via `IHandoffPackService` do not. D4: "same effective rules for every export (MD, Repomix, File Size Summary, Handoff)". `Export.Docx` / `Export.Pdf` have no exclusion code (grep) and need nothing; `FileSizeSummaryHandler` takes `config` and uses the traverser, covered by `EffectiveConfig`.
Proposal: pass the effective config into `IHandoffPackService` (it is created per `firstFolder` via `IHandlerFactory.CreateHandoffPackService`; the config is the current profile's) and add `HandoffPackBuilder.cs`, `IHandoffPackService`, `IHandlerFactory`/`HandlerFactory.cs` to §2; or declare handoff/overview out of scope for S3a (they run on the git root with their own `--config include`) and say so in §1 and `facts.md` D4. Recommendation: pass it; one parameter. Add Rule `RepomixExclusions.HandoffUsesEffective` with example "handoff with preset dotnet → `--ignore` contains `**/obj/**`".

### R5 (medium) — missing touched files and test sites
Verified by grep:
- `FolderProfileViewModel` constructed in `ActionRunnerTests.cs:42`, `ActionsViewModelTests.cs:52`, `MainWindowViewModelTests.cs:41`, `RecentFilesViewModelTests.cs:87`, `WatchedFolderServiceTests.cs:96`; `WatchedFolderService` in `MainWindowViewModelTests.cs:47`, `RecentFilesViewModelTests.cs:88`, `WatchedFolderServiceTests.cs:97`; `store.CreateDefault().Returns(_ => new VectorStoreConfig())` in 6 files. §2 names the classes, not these files. `ActionsViewModel` itself does not change its constructor (it uses `folders.EffectiveConfig`), so "constructor parameter" applies to `FolderProfileViewModel` and `WatchedFolderService` only; correct the sentence.
- `UnitTests/Handlers/RepomixArgumentsTests.cs` (5 call sites of `BuildRepomixArguments`) needs updating if the signature gains a parameter; make the new parameter optional (`IReadOnlyList<string>? ignoreGlobs = null`) to keep them green.
- NSubstitute: `IEffectiveExclusions.ApplyTo` on a substitute returns null (`VectorStoreConfig` is not virtual); tests need a real `EffectiveExclusions` with a fake `IPresetStore`, or a stub that returns the input. State it in §5.
- `Configuration/VectorStoreConfig/IVectorStoreConfig.cs` and `Exclusion/LegacyConfigAdapter.cs` use the lists; no change needed, list them as "unchanged, checked".
- `Configuration/Configuration.csproj`: presets JSON files copied to output are in Studio, fine; `ProfileMigration` needs `Newtonsoft`/STJ? no, none. `VecTool.Studio.csproj` needs `<Content Include="Presets\*.json" CopyToOutputDirectory>`: add to §2.

### R6 (medium) — resolver on the UI thread and disk reads
`WatchedFolderService.QueueSnapshot` runs on the UI thread on every `ProfilesChanged` (`WatchedFolderService.cs:107-118`) and would read up to 9 profiles x N preset files from disk. The Settings preview resolves on every edit. F4 (no cache) is fine for exports; for UI paths it is a hitch on a slow or network `%APPDATA%`.
Proposal: preview recalculates on edit with a short debounce (or only on focus-lost / checkbox change); `QueueSnapshot` resolves once per profile with presets loaded once per snapshot (cache scoped to one call, not across calls). Also note: `ProfilesChanged` fires only on save, so a preset edited outside the app does not refresh the watch exclusions until the next save/restart. Add to §4.

### R7 (medium) — migration vs D2
`facts.md` D2: "strips entries already in global **or the profile's presets**". Spec: only global, `Presets = []` (D5). Result: all 9 profiles keep 8-13 dotnet/flutter/kotlin names as extras (`obj, bin, x64, .gradle, .dart_tool…`), the preset layer is empty for them, and the Settings tab shows a wall of extras next to a suggestion "tick dotnet". Ticking dotnet then makes the extras duplicates (de-duplicated, source shown as preset, extras remain).
Proposal (for the user): keep spec behavior (D5) but add a "Remove entries already covered" button? Simpler: in the tab, mark extras that duplicate an effective higher layer with "(already in preset dotnet)" in the preview and drop them on Save (extras text is rewritten without covered entries). One rule, no auto-selection. Add example to `ExclusionSettings.EffectivePreview` or `EditsSelectedProfile`.

### R8 (low) — SchemaVersion default
"missing in JSON = 1" means the C# initializer is `1`; `new VectorStoreConfig()` in tests and in `FromAppConfig()` is then v1, while `CreateEmptyProfile()` sets 2. Fine for `LoadAll`, but state it so nobody sets the initializer to 2 (every old file would then skip migration). Add example to `ProfileMigration.StripGlobalEntries`: "JSON without `SchemaVersion` → treated as 1".
`LoadAll` swallows parse errors and returns an empty dictionary (`VectorStoreConfig.Persistence.cs:65-89`); migration then does nothing and a later save overwrites the unreadable file. Existing risk, but the backup-before-first-save should also cover "file exists but could not be parsed": add one sentence to §4.

### R9 (low) — Repomix per-folder and root
`RunRepomixAsync` takes one `targetDirectory`; the builder reads `.vtignore` from it. For handoff/overview the target is the git root (maybe a parent of the profile folder). Specify: `.vtignore` is read from `targetDirectory` only. Also `--ignore` plus `--config <file>` (handoff uses `ConfigFilePath` with `include`) combine in Repomix; add one manual-check line for handoff.
Also: the comma-in-pattern limit comes from a single `--ignore "a,b"` argument; Windows command-line length for 40+ globs is fine (<8191) but a long preset can exceed it: add "if the joined string exceeds 6000 chars, write a temporary `--config`" or just document the limit.

### R10 (low) — preset file edge cases
- Preset names come from profile JSON and file names: reject names with path separators or `..` (`Path.GetFileName(name) == name`), otherwise `presets\..\..\x`.
- `.json.bak` is overwritten by a second update: use the timestamp scheme of the profile backup.
- `Update(name)` when the user file was deleted: treat as seed.
- `version` missing or non-integer in a user file: treat as 0 (offer update), not a warning.
- `Names()` lists only valid files? Specify: lists every `*.json`; broken ones appear with a warning row.
- Culture: matching uses `OrdinalIgnoreCase` throughout (stated); add the Turkish-i example only if cheap.

### R11 (low) — open questions
§5 table has "—" everywhere, which is fine for the 13 rules, but the unresolved items above (R2 `*.`, R3 `!`, R4 handoff) are real questions. Add a short "Open questions with recommendation" list to §5 once the user answers.

### R12 (low) — scope and simplicity
Everything maps to the request (layers, presets, tab, Repomix parity). Candidates to cut or defer without losing the goal: `PresetDetector` (suggestion only, 1 rule, 8 examples), preset `version` + update/backup flow (F5; 2 rules). They are cheap, but each adds a UI row and a test; if Phase 2 time matters, ship S3a with seeding only and move detection/update to S3b. No simpler design covers the layered model; B (one engine) was already rejected for cost.

## Consistency checks (passed)
- §2, §3 diagrams and §3.2 agree on `EffectiveConfig`, `Resolve`, `ApplyTo`, `UpdateExclusionsAsync`; the sequence diagram's `RunRepomixAsync(folder, out, config)` matches `RepomixHandler.cs:44-49`.
- `Clone` (`VectorStoreConfig.Core.cs:69-77`) copies `WatchedFolders` too; `ApplyTo` must keep it (add to the §3 `ApplyTo` comment, otherwise the clone drops watched folders; low).
- `PerVectorStoreSettings` has no non-test caller (grep): deleting it plus `UnitTests/Configuration/PerVectorStoreSettingsTests.cs` is safe.
- `FromAppConfig()` callers: `LegacyConfigAdapter.cs:46` (known, backlog), `ProfileStore.CreateDefault` (replaced); the other hits are `RecentFilesConfig`/`PromptsConfig`.
- Header-only `.vtignore`: `MabDotIgnoreAdapter.cs:32-60` counts all lines (comments included) as patterns, so the created file also avoids the "No ignore patterns" ERROR for folders without `.gitignore` (nice side effect, worth one line in §4).
- `ExcludedFolderRule.AlwaysExcluded` (`.git`, `node_modules`) stays in `WatchedFolderService` after the change; mention it in §2 so it is not dropped in the rewrite.

## Proposed spec changes (summary)
1. §1 and `facts.md` D3: apply the R3 diff.
2. §3.1: add the final global list and the five preset contents (R1).
3. §4: replace the migration sentence (R2); add R6, R8, R9 notes.
4. §2: add `HandoffPackBuilder.cs`, `IHandoffPackService`, `IHandlerFactory`/`HandlerFactory.cs` (R4), the 8 test files and `RepomixArgumentsTests.cs` (R5), `VecTool.Studio.csproj` content items.
5. §5: add Rules/examples for R2, R4, R7, R8; add the open-questions list (R11).
