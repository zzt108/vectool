# Spec review — Avalonia parity S3b (Phase 1b)

Reviewed: `spec.md`, `facts.md`, `001 S3b.md` against the code (no code or spec file was changed).
Live profile file `%APPDATA%\VecTool\vectorStoreFolders.json` was only read: it has neither `IncludedFiles` nor `TestSolution`.
Repomix 1.8.0 behaviour was measured offline (`npx --offline repomix`) on a scratch folder.

## 1. Summary and verdict

**Verdict: needs changes (small), then ready for Phase 2.** The design is sound and small. The include check really sits
behind both traversal callers, no other `IVectorStoreConfig` implementer or substitute exists, and the JSON change is
backward compatible. No high-severity blocker. Nine medium findings are spec gaps (missing callers, stale UI, a wrong
picker start folder, Repomix semantics that differ from the MD export, and test feasibility); fix the wording before
the todo list is made.

What was checked and is fine:
- `FileValidator.IsFileExcluded` (`Handlers/Traversal/FileValidator.cs:39`) has exactly two callers: `FileSystemTraverser.cs:352` (used by MD export, File Size Summary, AiContextGenerator) and `FileValidator.cs:182` (`ShouldIncludeInExport`). `MDHandler.cs:73` and `FileSizeSummaryHandler.cs:143` both go through `EnumerateFilesRespectingExclusions`.
- `LegacyConfigAdapter.cs:99` calls `config.IsFileExcluded` (the config method, not the validator) for folders walked by `ProcessFolder`. It must stay include-free (the include list is a whole-file decision, not a path-ignore); the spec does not touch it. Correct.
- `IVectorStoreConfig` has one implementer (`VectorStoreConfig`) and no `Substitute.For<IVectorStoreConfig>` / mock anywhere (grep over all `.cs`). Adding a member is safe.
- `RunRepomixAsync` receives the config in all four Repomix paths: Repomix and Lean (`RepomixExporter.cs:12`), Handoff (`HandoffPackBuilder.cs:138`), Overview (`:168`).
- `--include` combines with `--ignore` as expected (`--include "**/*.cs" --ignore "**/*.g.cs"` gives `a.cs`, `sub/b.cs`, not `x.g.cs`).

Measured Repomix facts that drive R2, R5, R6:
- `--include "**/readme.md"` does **not** match `README.md` (case-sensitive).
- `--include "**/*.[cC][sS]"` matches nothing in 1.8.0, so character classes cannot emulate case-insensitivity.
- A `--config` file `include` and the CLI `--include` are **unioned**, not overridden (config `**/*.md` + CLI `**/*.cs` gave `.md` and `.cs` files).
- `--include "**/{a}.cs"` matched a file literally named `{a}.cs`; `**/!x.cs` matched nothing.

## 2. Findings

| ID | Sev | Finding | Evidence |
|---|---|---|---|
| R1 | medium | Picker start for 0 hits lands one folder too high: the dialog service passes the *parent* of the suggested path. | `AvaloniaDialogService.cs:77` (`Path.GetDirectoryName(suggestedPath)`); spec §3.2 "start: first hit, else the first selected folder" |
| R2 | medium | Repomix `--include` is case-sensitive, the MD export is case-insensitive. §4 states case-insensitive matching without saying it does not hold for Repomix; the workaround (char classes) does not work in 1.8.0. | `VectorStoreConfig.Filtering.cs:39` (`IgnoreCase`); measurements above |
| R3 | medium | Settings tab shows a stale test solution: `ExclusionSettingsViewModel` never subscribes to `ProfilesChanged`, and `Load()` is the only refresh. A solution picked by Run Tests while the Settings tab is loaded is not shown; "Clear" would act on a stale view. | `ExclusionSettingsViewModel.cs:73-84,212-239` (no `ProfilesChanged`); `FolderProfileViewModel.cs:76,477` |
| R4 | medium | §2 misses callers/tests of changed signatures: `UpdateExclusionsAsync` in `FolderProfileViewModelTests.cs:787,804` (compile error with a new required parameter); `ISolutionFinder` substitutes in `ConsumerSteps.cs:74`, `MainWindowViewModelTests.cs:43`, `ActionsViewModelTests.cs:37`; existing Run Tests tests `:218-290` (the "Solution Not Found" test `:231` no longer applies: 0 hits now opens the picker). | grep results listed in §3 |
| R5 | medium | §3.2 pseudo code reads `profile.TestSolution`; `ActionsViewModel` must not touch `CurrentConfig` (source-scan guard), so it has to read the effective `config.TestSolution` (works only because `Clone` copies the field). Also `ProfileName` is a live property; the name must be captured once at the start of the command, while `_paths.SuggestAsync(ProfileName, ...)` after the dialog keeps using the current one. | `EffectiveConfigGuardTests.cs:19`; `ActionsViewModel.cs:62`; `EffectiveExclusions.cs:63` |
| R6 | medium | `RepomixIncludeBuilder` rules are incomplete and its failure mode is silent. Missing: `"` (breaks the quoted argument; `RepomixIgnoreBuilder.Accept` already rejects it), `[`/`!` (match nothing, see measurements), trailing `.` other than exactly `*.`, blank entries. When every pattern is skipped, Repomix exports **everything** and the only notice is a log line. | `RepomixIgnoreBuilder.cs:107-130` (private `Accept`); `RepomixHandler.cs:350-366` |
| R7 | medium | Handoff protection by cloning the config is more fragile than needed, and the rule example is not testable as written. Because config `include` and CLI `--include` are unioned, any future caller passing `options.Include` plus a profile include would silently widen the pack. The example "Repomix args have no `--include`" cannot be asserted through the existing `IRepomixRunner` substitute (it only sees config and options). | `HandoffPackBuilder.cs:133-138`; `RepomixSteps.cs:56-60` |
| R8 | medium | Test feasibility gaps. (a) `FindSolutionFiles` walks upward to the drive root, so a fixture under `%TEMP%` also sees any `.sln`/`.slnx` in ancestor folders: "`.sln` only in a subfolder → `[]`" and exact-list examples are flaky unless the assertion is scoped to the fixture root. (b) `Exclusions.AllConsumersUseEffective` "only `.cs` files" needs real traversal on temp files; `ConsumerSteps` fakes the exporters and only captures the config. (c) The "profile switched during pick" example needs the `FolderProfileViewModel` instance, which `ActionsViewModelTests.Create()` hides. | `Core/Helpers/Configuration.cs:54-74`; `ConsumerSteps.cs:44-80`; `ActionsViewModelTests.cs:46-55` |
| R9 | low | Blank or null entries in a hand-edited `IncludedFiles` (`[""]`, `[" "]`) make the list "not empty" but match nothing, so the export is empty; `[null]` makes `Regex.Escape` throw and `FileValidator` swallows it (fails open = includes everything). Inconsistent. | `FileValidator.cs:46-52`; `VectorStoreConfig.Filtering.cs:15-19` |
| R10 | low | Shared matching: `IsFileIncluded` should reuse one private matcher with `IsFileExcluded` instead of a copy (the `*.` fast path and regex differ today: `Path.HasExtension` vs `^[^.]+$`, e.g. `.gitignore`). `RegexOptions.IgnoreCase` without `CultureInvariant` is culture-dependent (Turkish locale). | `VectorStoreConfig.Filtering.cs:31-48` |
| R11 | low | Scope statement is incomplete: the Git Changes action also writes an MD export (`ActionsViewModel.cs:110-113`), so the include list applies to that half but not to the changes file; DOCX/PDF exporters (`ProcessFolder` path, not in Studio) ignore it; Project Overview is added although `facts.md` S2 lists only MD, File Size Summary, Repomix/Lean; §3.3 order omits the Layer 2 marker check that runs after validity (`FileSystemTraverser.cs:368`). | as cited |
| R12 | low | The "warn above `MaxSafeArgumentLength` for the joined `--ignore` + `--include` length" change is already true: the check measures the whole argument line. No code change needed. | `RepomixHandler.cs:83-88` |
| R13 | low | Serialization is `System.Text.Json`, not Newtonsoft (the `[JsonConstructor]` in `VectorStoreConfig.Core.cs:1,16` is Newtonsoft and inert). New public get/set properties are enough. Consequences to state: every profile gets `"IncludedFiles": []` and `"TestSolution": null` at the next save; an older VecTool build ignores and then drops them. Round-trip cases should cover missing, `null` and filled values. | `VectorStoreConfig.Persistence.cs:82,107,131` |
| R14 | low | Remembered-path edge cases: `null`/whitespace stored value should count as "none"; a stale path stays in the profile (and in Settings) while discovery finds exactly one hit; a profile removed during the picker makes `UpdateTestSolutionAsync` return `false` silently. | `FolderProfileViewModel.cs:102-112` pattern |
| R15 | low | Simplification: `Exists` on `ISolutionFinder` plus a stored path is the smallest testable seam; keep it. No simpler design found for the include list; the profile-level `IncludedFiles` through `IsFileExcluded` is minimal. | - |

## 3. Proposed spec changes

Rule wording in §5 is the user's: R7 and R8 only propose example wording; nothing is applied.

### R1 picker start for 0 hits

```diff
-  else picked = PickOpenFile(start: hits[0] ?? FolderPaths[0], filters *.sln;*.slnx)
+  else picked = PickOpenFile(start: hits[0] ?? Path.Combine(FolderPaths[0], "x.sln"), filters *.sln;*.slnx)
```
```diff
-`RunTestsAsync` ... picker for 0 or 2+ hits (start: first hit, else the first selected folder)
+`RunTestsAsync` ... picker for 0 or 2+ hits (start: first hit, else a dummy file name inside the first selected folder,
+because `PickOpenFileAsync` opens the *parent* of the suggested path: `AvaloniaDialogService.cs:77`)
```
Example in `RunTests.PickerWhenNotUnique`: "0 hits → picker starts in the first selected folder (suggested path `<folder>\x.sln`)".

### R2 Repomix case sensitivity

```diff
 - **Whitespace and case:** include entries are trimmed on Save; matching is case-insensitive (`readme.md` matches `README.md`).
+ - **Whitespace and case:** include entries are trimmed on Save; MD export and File Size Summary match case-insensitively
+   (`readme.md` matches `README.md`). Repomix 1.8.0 `--include` is case-sensitive and has no case-insensitive glob
+   (`[cC][sS]` classes match nothing), so Repomix needs the exact case. Documented limit; USER_GUIDE says so.
```
Add to the `RepomixExclusions.IncludeGlobs` examples (plain test or scenario note): `[readme.md]` → `--include "**/readme.md"` (no case folding).

### R3 Settings refresh

```diff
-- `Settings/ExclusionSettingsViewModel.cs` — third text `IncludedFilesText` in the dirty/Save/Revert set; read-only `TestSolution` + `ClearTestSolutionCommand` (saves at once, not part of Save/Revert); ...
+- `Settings/ExclusionSettingsViewModel.cs` — third text `IncludedFilesText` in the dirty/Save/Revert set (`EditCopy`, `RecomputeDirty`, `Load`, `SaveCoreAsync`, also the unsaved-switch save); read-only `TestSolution` + `ClearTestSolutionCommand` (saves at once, not part of Save/Revert). `TestSolution` is filled in `Load` and refreshed on `FolderProfileViewModel.ProfilesChanged` (only that property, never a full `Load`, so pending exclusion edits stay pending); ...
```
New example in `ExclusionSettings.TestSolution`: "Run Tests saves a pick while the tab shows that profile → the row shows the new path without a profile switch".

### R4 list the missing callers

```diff
 **Tests:**
+- `VecTool.Studio.Tests/FolderProfileViewModelTests.cs` (`:787,804`) — `UpdateExclusionsAsync` callers; put `includedFiles` as the last parameter (`IReadOnlyList<string>? includedFiles = null` = unchanged) or update both calls.
+- `VecTool.Specs/Steps/ConsumerSteps.cs` (`:74` finder substitute; `Exists` defaults to `false`, "Tests" action keeps working), `VecTool.Studio.Tests/MainWindowViewModelTests.cs:43`, `ActionsViewModelTests.cs:37`: substitutes of `ISolutionFinder`, no change expected, re-run.
 - `VecTool.Studio.Tests/ActionsViewModelTests.cs` — existing Run Tests cases (`:218`) adapted ...
+  `RunTests_NoSolution_ShowsError` (`:231`) is replaced: 0 hits now opens the picker, and "Solution Not Found" disappears.
```

### R5 effective config and captured profile name

```diff
-remembered = profile.TestSolution
+remembered = config.TestSolution          // config = _folders.EffectiveConfig (the guard test forbids CurrentConfig; Clone copies the field)
+profile = ProfileName                     // captured once, before any dialog
```
```diff
 - **Profile switched while the picker is open:** the pick is saved to the profile captured at the start of the command (name captured before the dialog), not the current one.
+ - **Profile switched while the picker is open:** `RunTestsAsync` stores `var profile = ProfileName` before the first dialog and passes it to `UpdateTestSolutionAsync`; the config used for discovery is the one read at the start. If that profile was removed meanwhile, `UpdateTestSolutionAsync` returns `false`, nothing is saved, the tests still run.
```

### R6 `RepomixIncludeBuilder` rules

```diff
-- A pattern containing `,` (Repomix splits on commas) or `/`, `\` (not a file name) → skipped, warning.
-- All patterns skipped → no `--include`: Repomix then exports every non-ignored file while MD export follows the list; the warning says so.
+- A blank pattern is ignored silently. A pattern ending in `.` (any, not only `*.`), or containing `,` (Repomix splits on commas),
+  `"` (breaks the quoted argument), `/`, `\` (not a file name), `[` or a leading `!` (match nothing in Repomix 1.8.0) → skipped, with a reason.
+  Reuse `RepomixIgnoreBuilder`'s `Accept` rules (make them `internal` and shared) instead of a second copy.
+- All patterns skipped → no `--include`: Repomix would export every non-ignored file. The run is **not** stopped, but the
+  user sees a warning (`userInterface.ShowMessage` warning "Include list not applied to Repomix: <reasons>"), not only a log line.
+  Some patterns skipped → the same message names them (Repomix output is then narrower than the MD export).
```
Add examples to `RepomixExclusions.IncludeGlobs`: `[a"b]` → skipped; `[*.cs, *.]` → `--include "**/*.cs"` + warning.

### R7 handoff guard and testable example

Option (simpler than the clone): in `RunRepomixAsync`, use the profile include list only when `options.Include is null`
(the handoff passes its own list), so no caller can add the profile list on top of an explicit one.

```diff
-- `HandoffPackBuilder.cs` — `BuildAsync` passes a clone of `config` with `IncludedFiles` emptied (`:138`); `BuildOverviewAsync` unchanged (gets the include list).
+- `RepomixHandler.cs` (`RunRepomixAsync`) — profile `IncludedFiles` become `--include` globs only when `options.Include is null`; the handoff always sets `options.Include`, so it never gets the profile list (Repomix unions `--config` include and CLI `--include`, measured). `HandoffPackBuilder` is unchanged; `BuildOverviewAsync` gets the list.
```
(If the clone is kept: `config?.Clone()` with `IncludedFiles = []`, null-safe, since `config` is optional.)

Example wording for `RepomixExclusions.HandoffIgnoresIncludeFilter` (seam-testable; the existing `RepomixSteps` sees config and options only):
```diff
-| profile include `[*.cs]`, handoff → Repomix args have no `--include`; overview → `--include "**/*.cs"` |
+| profile include `[*.cs]`, handoff → the runner receives options with its own `Include` list, so the profile list is not turned into `--include` (asserted on `RepomixHandler.BuildIncludeGlobs(config, options)` or the config seen by the runner); overview → the runner receives options without `Include` and a config whose include list yields `**/*.cs` |
```
Name the small internal helper (for example `RepomixHandler.BuildIncludeGlobs(VectorStoreConfig?, RepomixOptions)`) in §2 so the step can call it, as `BuildIgnore` is called today.

### R8 testability

```diff
-| `RunTests.SolutionDiscovery` | New | folder has `A.sln` → `[A.sln]`; ... `.sln` only in a subfolder → `[]` |
+| `RunTests.SolutionDiscovery` | New | (asserted on the hits **inside the fixture root**, because the upward walk also sees ancestors of `%TEMP%`) folder has `A.sln` → `[A.sln]`; ... `.sln` only in a subfolder → none inside the fixture |
```
- §2 Tests: add the step classes and fixtures actually needed: `RunTestsSteps.cs` (reuse the `ActionsViewModel` wiring from `ConsumerSteps` instead of copying it), an include step for real traversal on a temp folder (for the "only `.cs` files" example of `Exclusions.AllConsumersUseEffective`: run the real `MDHandler`/`FileSizeSummaryHandler` over the temp tree, not the faked exporters), and the profile-switch example needs a test that keeps the `FolderProfileViewModel` (add a `Create(out folders)` overload to `ActionsViewModelTests`). The example is feasible: two profiles in `_store.LoadAll()`, and `PickOpenFileAsync` returning via a callback that sets `folders.SelectedProfile = "q"` before returning the path.
- State where `Exclusions.AllConsumersUseEffective` stays "Changed" but `ExclusionSettings.EditsSelectedProfile` also needs its description to name the include text (the user approves wording).

### R9 blank and null entries

```diff
-- `VectorStoreConfig.Filtering.cs` — new `IsFileIncluded(string fileName)`: empty list → `true`; otherwise the same matching as `IsFileExcluded` ...
+- `VectorStoreConfig.Filtering.cs` — new `IsFileIncluded(string fileName)`: entries that are null or blank are ignored; no usable entry → `true`; otherwise the same matching as `IsFileExcluded` ...
```
Add example to `Exclusions.IncludeFilter`: include `[" "]` → `a.cs` yes (list counts as empty).

### R10 shared matcher

```diff
+- `VectorStoreConfig.Filtering.cs` — extract the pattern loop of `IsFileExcluded` into one private `MatchesAny(IEnumerable<string>, string fileName)` used by both methods, so `*.` and wildcard semantics cannot drift. Culture: add `RegexOptions.CultureInvariant` there only if the existing exclude behaviour may change with it (decide in Phase 2; low risk).
```

### R11 scope text

```diff
-Applies to Convert to MD, File Size Summary, Repomix, Repomix Lean and Project Overview. Not to the LLM Handoff Pack ... and not to the watched-folder scan (folders only).
+Applies to Convert to MD, the MD half of Git Changes, File Size Summary, Repomix, Repomix Lean and Project Overview (added by this spec; `facts.md` S2 lists only the first four, update it). Not to the changes file of Git Changes, the LLM Handoff Pack (own include list), the watched-folder scan (folders only) or the DOCX/PDF exporters (not in Studio, `ProcessFolder` path).
```
```diff
-Per file, in this order: gitignore/`.vtignore` matcher → excluded lists (`IsFileExcluded`) → include list (`IsFileIncluded`) → validity (empty, binary).
+Per file, in this order: gitignore/`.vtignore` matcher → excluded lists and include list (`FileValidator.IsFileExcluded`) → validity (empty, binary) → Layer 2 marker.
```

### R12 drop the redundant length change

```diff
-`RunRepomixAsync` builds them from `vectorStoreConfig.IncludedFiles` next to `BuildIgnore`; logs skipped patterns and warns above `MaxSafeArgumentLength` for the joined `--ignore` + `--include` length.
+`RunRepomixAsync` builds them from `vectorStoreConfig.IncludedFiles` next to `BuildIgnore` and logs skipped patterns; the existing `MaxSafeArgumentLength` check already measures the whole argument line, no change.
```
Also drop "the existing 6000-char warning now covers `--ignore` + `--include` together" in §4 (keep: "include globs are short").

### R13 serialization wording

```diff
 Both fields are optional; an old file loads with `IncludedFiles = []`, `TestSolution = null`.
+Profiles are read and written with `System.Text.Json` (`VectorStoreConfig.Persistence.cs`): public get/set properties are enough. Every profile gets `"IncludedFiles": []` and `"TestSolution": null` at the next save; an older VecTool build ignores the fields and drops them on its next save. Round-trip test cases: fields missing, `"TestSolution": null`, `"IncludedFiles": null` (setter guard), filled values.
```

### R14 remembered path edge cases

```diff
 if remembered != null && fileExists(remembered) → run it (no dialog)
+if string.IsNullOrWhiteSpace(remembered) → treated as none
```
```diff
-A stale remembered path (file deleted) is not cleared automatically: the next pick overwrites it.
+A stale remembered path (file deleted) is not cleared automatically: the next pick overwrites it. When discovery finds exactly one hit the stale value stays; the Settings row shows it, "Clear" removes it. (Acceptable; no extra code.)
```

### R15

No change; confirmed: keep `ISolutionFinder.Exists` and the profile-level include list as designed.

## 4. Diagrams

§6 diagrams match §3 (Run Tests flow and include-filter components). If R7 option "guard in `RunRepomixAsync`" is taken, change the edge `E --> H` to "Handoff Pack (own include list)" and add `E --> RB` already present; if R1 is taken, the "PickOpenFile (start: ...)" node text becomes "first hit or dummy file in first folder".
