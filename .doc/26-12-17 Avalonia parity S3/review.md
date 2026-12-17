# Review — Avalonia parity S3a: layered exclusions and Settings tab (Phase 4)

Branch `feature/s3a-layered-exclusions`, compared with `master` (working tree, uncommitted: 37 tracked files changed, +898/−286, plus the new files listed in spec §2). Reviewed 2026-12-17.

## 1. Summary & verdict

**Verdict: ready to commit; one medium finding (R1) worth a small follow-up before merge, the rest are low/nit.**

The layered model is implemented as specified: `EffectiveExclusions` unions global, presets and extras with first-source-wins; every Studio action and the watched-folder scan go through the single seam (`FolderProfileViewModel.EffectiveConfig` / `EffectiveExcludedFoldersOfAllProfiles`); Repomix gets `--ignore` globs from the effective lists and the target folder's `.vtignore`; handoff and overview pass the effective config; migration v1 → v2 with backup runs on load; the Settings tab edits presets and extras with preview, filter, revert, unsaved-change question and `.vtignore` create/open. All 15 rules have scenarios.

Build and tests (2026-12-17, this review):

| Project | Result |
|---|---|
| `dotnet build VecTool.sln` | 0 errors, 13 warnings (all pre-existing, none in new code; e.g. CS0108 in `LegacyConfigAdapterTests`) |
| `UnitTests` | 535 passed, 3 skipped, 0 failed |
| `VecTool.Studio.Tests` | 251 passed |
| `VecTool.Specs` | 75 passed (15 feature rules + Meta) |
| `Export.Docx.Tests` / `Export.Pdf.Test` | 3 + 3 passed |
| `VectorStore.OpenAI.Test` | prints no result with `--no-build` (unchanged by this feature, not investigated) |

## 2. Guided manual check

Ran twice with the user (`manual-check.md`):

- Run 1: migration of the real `vectorStoreFolders.json` (backup `.bak-20261217-072610`, all profiles `SchemaVersion` 2), 5 presets seeded, `dotnet` suggested, Save stored `presets=dotnet` + extra `docs-old`, MD and Repomix exports both kept `src/a.cs` and dropped `obj/x.txt` and `docs-old/y.md` (log: `Repomix --ignore: 24 globs, 301 chars`), `.vtignore` created only after Yes. Old profiles keep their non-global entries as extras, as designed.
- Run 2 (H1): header sorting and the filter box work (user report; "filter stays while toggling a preset" not reported separately, covered by scenarios).
- Not seen visually: the preview's Source column text (logic covered by `ExclusionSettings.EffectivePreview`). Accepted.
- Finding F1 of the check (pre-existing `[ERROR]` lines from the MD export's ignore matcher when a folder has no `.gitignore`/`.vtignore`) belongs to the existing backlog item for `MabDotIgnoreAdapter`.

## 3. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §2 Configuration: `ExclusionPreset`, `IPresetStore`/`FilePresetStore`, `IEffectiveExclusions`/`EffectiveExclusions`, `PresetDetector`, `ProfileMigration`, `Presets`/`SchemaVersion`, `CreateEmptyProfile`, `PerVectorStoreSettings` deleted | ✅ | |
| §2 Handlers: `RepomixIgnoreBuilder`, `--ignore` in `BuildRepomixArguments`, TODO removed, handoff/overview pass config | ✅ | Config travels via `BuildAsync`/`BuildOverviewAsync` parameters, `IHandlerFactory` unchanged (deviation D-1, recorded in todo C3) |
| §2 ViewModels: `EffectiveConfig`, `UpdateExclusionsAsync`, 7 action call sites, watched-folder scan, `ExclusionSettingsViewModel`, `IVtIgnoreFiles`, `MainWindowViewModel.Settings` | ✅ | |
| §2 Studio: 5 preset files + csproj `Content`, `App.config` trimmed to the §3.1 global row, `ProfileStore` migrates, `VtIgnoreFiles`, DI + seeding, Settings tab | ✅ | Migration/backup logic lives in `Configuration/VectorStoreConfig/ProfileFile.cs` (deviation D-2, recorded in todo E3) |
| §2 Tests: `VecTool.Specs` in the solution, `*.feature.cs` gitignored, `rules-overview.md` generated, `PerVectorStoreSettingsTests` deleted, construction sites updated | ✅ | |
| §2 Docs: `CLAUDE.md`, `USER_GUIDE.md`, `ARCHITECTURE.md`, `plans-issues.md` | ✅ | |
| §3.2 first source wins, trim, `OrdinalIgnoreCase` | ✅ | `EffectiveExclusions.Layered` |
| §3.2 presets read on every resolve, no cache | ✅ | |
| §3.2 watched-folder scan: presets loaded once per snapshot call | ⚠️ | Read once per profile per snapshot (deviation D-3, recorded in todo D2; small files, UI thread) |
| §3.2 unsaved changes: question after the switch, Yes saves to old profile | ✅ | `ExclusionSettingsViewModel.SwitchAsync` |
| §3.2 covered extras marked "already in" and dropped on Save | ✅ | `SaveCoreAsync` keeps only `Source == "profile"` entries |
| §3.2 300 ms typing debounce, injectable delay | ✅ | |
| §3.2 `--ignore` length logged, warning above 6000 chars | ✅ | Warning is on the whole argument line, not only the `--ignore` part (stricter, fine) |
| §4 broken preset: warning "in the tab + status message at export" | ❌ | Tab: yes. Export: only a log line from `FilePresetStore`, no status message (R1) |
| §4 backup before first save also when the file could not be parsed (R8) | ✅ | `ProfileFile.ExistsButUnreadable` |
| §4 seeding failure logged, app starts | ✅ | `ServiceProviderFactory.SeedPresets` |
| §4 `.vtignore` created only after confirmation, never overwritten | ✅ | `FileMode.CreateNew` |
| §5 all rules have scenarios | ✅ | 15 rules (14 from the spec + `ExclusionSettings.PreviewFilter`) |
| §5 manual check | ✅ | See section 2 |

Recorded deviations: D-1 `IHandlerFactory` unchanged; D-2 `ProfileFile` in Configuration; D-3 presets per profile per snapshot; D-4 new rule `ExclusionSettings.PreviewFilter` (H1, approved); D-5 unsaved-changes question after the switch (spec §5 note). None changes behaviour the user relies on.

## 4. Findings

| ID | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| R1 | Medium | `FolderProfileViewModel.EffectiveConfig` → `EffectiveExclusions.ApplyTo`; `ActionsViewModel` | A profile whose preset is missing or broken exports silently with fewer exclusions: `ApplyTo` discards `Resolve(...).Warnings`, and the actions show nothing. Spec §4 asks for a status message at export. The user only sees it if they open the Settings tab or the log. | Expose the warnings with the effective config (e.g. `EffectiveConfigWithWarnings()` or a `Warnings` property on the resolve result used by `ActionsViewModel`) and show them in the status line after the action (no modal). One scenario under `Exclusions.BrokenPresetWarns`: "export with missing preset → status shows the warning". |
| R2 | Low | `RepomixIgnoreBuilder.Accept` | A pattern containing `"` (in an extra, a preset or `.vtignore`) breaks the quoted `--ignore "<...>"` argument, so Repomix fails or mis-parses. Only `,` and a trailing `.` are rejected. | Skip patterns containing `"` with a reason, like `,`. One example row in `RepomixExclusions.FromEffective`. |
| R3 | Low | `RepomixIgnoreBuilder` (`.vtignore` lines) | Translation differs from gitignore in two corners: `foo` (no slash) becomes `**/foo`, which may not drop the contents of a folder named `foo` in Repomix's matcher; `/build` becomes `build/**` and does not drop a file named `build`. The MD export handles both. | Either emit both forms (`**/foo` and `**/foo/**`; `build` and `build/**`), or document it in the user guide's Repomix differences. Cheap: emit both. |
| R4 | Low | `VecTool.Specs/Features/Exclusions.feature` | `Exclusions.AllConsumersUseEffective` checks Convert to MD and the watched scan only; the other six actions rely on the same one-line change and on `ActionsViewModelTests` that use `Arg.Any<VectorStoreConfig>()`. A future revert of one call site to `CurrentConfig` would stay green. | Turn the scenario into an outline over the seven action names (the step vocabulary already exists). Can also go into Phase 5. |
| R5 | Nit | `ExclusionSettingsViewModel.OnTextEdited` | The previous `CancellationTokenSource` is cancelled but never disposed. Harmless (no timer registration outlives the delay), but a leak pattern. | `_typing?.Cancel(); _typing?.Dispose();` |
| R6 | Nit | `ExclusionSettingsViewModel.SwitchAsync` | If saving to the old profile fails after "Yes", the error is shown and then the new profile loads, so the typed edits are gone. Matches the rule ("old values kept"), but the user loses the text. | Accept, or keep the old profile loaded when the save fails (the combo already switched, so this would need the edit copy kept aside). Recommend: accept. |

No memory leaks found beyond R5: the Settings VM subscribes to `FolderProfileViewModel` events, both are singletons with the app's lifetime. No threading issue: the watched-folder snapshot resolves on the UI thread (`QueueSnapshot`), as before.

Pre-existing, not this feature: `[ERROR]` noise from the MD export matcher without ignore files (backlog, `MabDotIgnoreAdapter`); `LegacyConfigAdapter.LoadFromRoot` fallback ignores profiles (backlog, spec §4).

## 5. Recommended follow-ups

1. R1 (status message for preset warnings at export): small, user-visible, closes a spec item. Recommended before merge.
2. R2 + R3 (`RepomixIgnoreBuilder` hardening): a few lines and example rows. Recommended before merge, same task.
3. R4: Phase 5 (test review) or together with R1.
4. R5: one line, together with any of the above.
5. R6: accept.

## 6. As-built diagrams

Components as built. Deviations from spec §6: the handoff path carries the config through `IHandoffPackService` (not `IHandlerFactory`); the migration and backup sit in `ProfileFile` (Configuration), `ProfileStore` delegates; the watched-folder scan goes through `FolderProfileViewModel`, not straight to `EffectiveExclusions`.

```plantuml
@startuml
package "VecTool.Studio" {
  [ExclusionSettingsView] as View
  [ProfileStore] as PS
  [HandoffPackService] as HPS
  [VtIgnoreFiles] as VTI
  [Presets/*.json\n(built-ins)] as BI
}
package "VecTool.Studio.ViewModels" {
  [ExclusionSettingsViewModel] as SVM
  [FolderProfileViewModel\nCurrentConfig / EffectiveConfig\nEffectiveExcludedFoldersOfAllProfiles] as FVM
  [ActionsViewModel] as AVM
  [WatchedFolderService] as WFS
}
package "Configuration" {
  [EffectiveExclusions] as EE
  [FilePresetStore] as PST
  [ProfileFile\n(load, migrate, backup)] as PF
  [ProfileMigration] as MIG
  [PresetDetector] as DET
}
package "Handlers" {
  [HandoffPackBuilder] as HB
  [RepomixHandler] as RH
  [RepomixIgnoreBuilder] as RIB
  [MD / FileSize / Git / Tests] as H
}
database "%APPDATA%\\VecTool" {
  [vectorStoreFolders.json\n+ .bak-<time>] as JSON
  [presets\\*.json] as PJ
}
View --> SVM
SVM --> FVM : UpdateExclusionsAsync
SVM --> EE : Resolve (preview)
SVM --> DET : suggestions
SVM --> PST : Names / Update
SVM --> VTI : .vtignore
AVM --> FVM : EffectiveConfig
WFS --> FVM : EffectiveExcludedFoldersOfAllProfiles
FVM --> EE : ApplyTo / Resolve
EE --> PST
PST --> PJ
PST ..> BI : seed / update
FVM --> PS
PS --> PF
PF --> MIG
PF --> JSON
AVM --> H
AVM --> RH
AVM --> HPS : BuildAsync(config)
HPS --> HB
HB --> RH : RunRepomixAsync(config)
RH --> RIB : lists + .vtignore
@enduml
```

Export with effective exclusions, as built (after the R1 fix: the runner asks for the warnings separately and shows them in the status line).

```plantuml
@startuml
actor User
participant "ActionsViewModel" as A
participant "FolderProfileViewModel" as F
participant "EffectiveExclusions" as E
participant "FilePresetStore" as P
participant "RepomixHandler" as R
participant "RepomixIgnoreBuilder" as B

User -> A : Export to Repomix
A -> F : EffectiveConfig
F -> E : ApplyTo(CurrentConfig)
E -> E : global (App.config)
loop each preset in profile.Presets
  E -> P : TryLoad(name)
  alt missing or invalid
    P --> E : null + warning (logged)
  else ok
    P --> E : preset lists
  end
end
E -> E : union, first source wins
E --> F : clone with effective lists
F --> A : config
A -> F : EffectiveWarnings() (after the action, R1 fix)
F -> E : Resolve(CurrentConfig).Warnings
A -> A : StatusText = "Exclusion warnings: ..."
A -> R : RunRepomixAsync(folder, out, config)
R -> B : Build(folders, files, .vtignore lines)
B --> R : globs + skipped
R -> R : log skipped, glob count, length
R -> R : repomix --ignore "<globs>" ...
R --> A : result
@enduml
```

## 7. Follow-up outcome (2026-12-17)

User chose to fix R1, R2, R3, R5 (todo section I); R4 and R6 open (R4 → Phase 5, R6 accepted).

| ID | Outcome |
|---|---|
| R1 | Fixed: `ActionRunner` writes `Exclusion warnings: ...` to the status line after a successful action (`FolderProfileViewModel.EffectiveWarnings()`); scenario under `Exclusions.BrokenPresetWarns`. Not checked in the real app (status line binding unchanged). |
| R2 | Fixed: patterns with `"` skipped with a reason; scenario under `RepomixExclusions.FromEffective`. |
| R3 | Fixed: literal `.vtignore` names get both `x` and `x/**` forms (`/build` → `build`, `build/**`; `secrets` → `**/secrets`, `**/secrets/**`); wildcard lines unchanged. |
| R5 | Fixed: previous typing `CancellationTokenSource` disposed. |

Tests after the fixes: `UnitTests` 535 pass / 3 skipped, `VecTool.Studio.Tests` 251, `VecTool.Specs` 78, Export 3+3.

## 8. Re-run after the Phase 5 follow-ups (2026-12-17)

Phase 4 repeated on the final working tree (39 tracked files, +955/−286, plus the new files of spec §2) after follow-up sections I and J.

**Verdict: ready to commit. No open finding above nit.**

| Project | Result |
|---|---|
| `dotnet build VecTool.sln` | 0 errors, 13 warnings (same as before, none in new code) |
| `UnitTests` | 539 passed, 3 skipped, 0 failed |
| `VecTool.Studio.Tests` | 251 passed |
| `VecTool.Specs` | 92 passed |
| `Export.Docx.Tests` / `Export.Pdf.Test` | 3 + 3 passed |
| `VectorStore.OpenAI.Test` | still prints no result (unchanged by this feature, not investigated) |

- Spec compliance: the one ❌ of section 3 (§4 broken preset: status message at export) is now ✅ via `ActionRunner.ReportExclusionWarnings` + `FolderProfileViewModel.EffectiveWarnings()`. All other rows unchanged. `Exclusions.AllConsumersUseEffective` now pins all eight actions plus the watched scan (R4 closed by J2); `.vtignore` read path covered (J1).
- Production code changed since section 7: only `RepomixHandler.BuildIgnore` became `internal` (+ `InternalsVisibleTo VecTool.Specs`), nothing behavioural. The rest of J is tests and steps.
- Manual check: not repeated. The R1 status line was not seen in the real app (binding unchanged, covered by scenario); a second run is optional.

| ID | Severity | Finding | Proposal |
|---|---|---|---|
| R7 | Nit | `ReportExclusionWarnings` overwrites the "Finished" status text with the warning, so the user does not see the success text when a preset is broken. | Accept (the warning is the more useful line), or append "Finished. " in front. |
| R6 | Nit | Unchanged: typed edits are lost when the save to the old profile fails. | Accept. |

Follow-ups: none required. Optional: Phase 6 (DRY/SOLID), then commit.

## 9. Re-run after the Phase 6 follow-ups (2026-12-17)

Phase 4 repeated on the final working tree (41 tracked files, +1031/−289, 30 untracked paths) after follow-up section K (K1–K8, pure refactoring).

**Verdict: ready to commit. No open finding above nit.**

| Project | Result |
|---|---|
| `dotnet build VecTool.sln` | 0 errors, 13 warnings (same as before, none in new code) |
| `UnitTests` | 545 passed, 3 skipped, 0 failed |
| `VecTool.Studio.Tests` | 264 passed |
| `VecTool.Specs` | 92 passed (count unchanged: K is behaviour-neutral) |
| `Export.Docx.Tests` / `Export.Pdf.Test` | 3 + 3 passed |

- Spec compliance: unchanged, all rows ✅. K4 verified: `".vtignore"` literal appears in production code only in `VtIgnore.FileName`. K5 verified: `EffectiveConfigGuardTests` fails if `ActionsViewModel` / `ActionRunner` mention `CurrentConfig`; neither does.
- K6 as built (deviation from the as-built diagram in section 6): the warnings no longer come from a second `EffectiveWarnings()` resolve. `FolderProfileViewModel.EffectiveConfig` stores `LastResolveWarnings` from the same resolve the export used; `ActionRunner` calls `ClearResolveWarnings()` before the body and reports after a successful body. So the export reports what it really excluded, even if a preset file changed mid-run.
- Manual check: not repeated. K changed no behaviour that the check covers; the status-line text for R1 was still not seen in the real app (optional).

| ID | Severity | Finding | Proposal |
|---|---|---|---|
| R8 | Nit | `EffectiveConfig` is a property getter with a side effect (it sets `LastResolveWarnings`). A non-action reader of `EffectiveConfig` between `ClearResolveWarnings()` and the report could overwrite the warnings. Today only actions read it, and `IsBusy` serialises them. | Accept; or rename to a method `ResolveEffective()` if a second reader ever appears. |
| R7, R6 | Nit | Unchanged (see section 8). | Accept. |

Follow-ups: none required. Next: commit (message approval first), then `/ship` or push to PR #12.
