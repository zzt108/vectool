# Roast — Avalonia parity S3a (layered exclusions)

Process: `bs-shortlist`. Facts: `facts.md`. Five sketches (A–E), user picked A, B, E (2026-12-17). One critic round (Sonnet), then one fix check each for the survivors.

## Dropped before critique
- **C. Separate settings file** (`profileSettings.json`): a storage detail, folded into the survivors (both keep settings in `vectorStoreFolders.json` through `FolderProfileViewModel`'s dictionary).
- **D. Repomix via generated `repomix.config.json`**: an integration detail; would collide with a project's own `repomix.config.json`. Survivors use `--ignore`.

## A. Layered lists, two engines — SURVIVES (recommended)

Idea: profile JSON gets `Presets`; `ExcludedFiles/ExcludedFolders` become profile extras; preset files `%APPDATA%\VecTool\presets\<name>.json` seeded from built-ins; effective lists = global ∪ presets ∪ extras; legacy name/wildcard matching unchanged; `.gitignore`/`.vtignore` unchanged (Layer 1); Settings tab edits the selected profile through `FolderProfileViewModel`.

Critic findings (all checked):
- Serious: `WatchedFolderService.cs:116` reads raw profile `ExcludedFolders`; after migration Recent Files watching would stop excluding `obj`, `bin`. → **F1**
- Serious: Repomix glob translation is lossy (`*.` has no glob form, `.vtignore` negations lost, case). → **F2**
- Serious: migration guesses; presets start empty. → **F3**
- Serious: preset files edited outside the app are not seen. → **F4**
- Minor: effective preview cannot show `.vtignore` results without the traverser; clone step can be forgotten (→ F1); unknown preset only logged (→ F4); seeding never updates (→ F5); multi-folder profiles get one preset set but per-folder `.vtignore` buttons.

Fixes:
- **F1** One `IEffectiveExclusions.Resolve(profile) → (files, folders, warnings)`; the only source of exclusion lists for exports (clone built in one place: handler factory / `ActionRunner`) and `WatchedFolderService`.
- **F2** Repomix gets `**/<folder>/**` and `**/<pattern>`; `*.` skipped, `.vtignore` negations skipped, both logged; patterns with a comma skipped with a warning. Documented: MD and Repomix exports can still differ there.
- **F3** One-time, backed-up migration: strip only entries equal (trim, case-insensitive) to the global list; `Presets` empty (D5); leftovers stay as extras, visible in the tab; `SchemaVersion` marks it done.
- **F4** Presets read from disk on each resolve; a missing or broken preset → warning shown in the tab and as a status message at export.
- **F5** Built-in presets carry a `version`; seeding only copies absent files; a newer built-in is offered as "update preset".

Fix check: holds, with these additions:
- `PerVectorStoreSettings` (`PerVectorStoreSettings.cs:44-72`) is a second "effective list" engine (diff against global, `UseCustom*`): retire it (and its tests) or route through the resolver.
- Migration makes old profiles follow later `App.config` edits: intended (D-layered model), document it.
- `VectorStoreConfig.Clone` (`VectorStoreConfig.Core.cs:74-75`) copies only the lists: the effective clone carries resolved lists; keep `Presets` out of handler-facing behavior.
- Keep property names `ExcludedFiles/ExcludedFolders` (used by `FileSystemTraverserTests`, `GitChangesHandlerMockTests`, `LegacyConfigAdapterTests`).

Open flaws left: Repomix differs for `*.`, negations; effective preview shows lists only (not `.vtignore` results).

## B. One engine, everything gitignore — SURVIVES (expensive)

Idea: all layers are gitignore lines in one MAB.DotIgnore matcher per root (global → presets → profile extra lines → `.gitignore` → `.vtignore`); legacy Layer 2 removed; Repomix gets the same lines.

Critic findings (checked):
- "Fatal": negation cannot re-include under an excluded directory. Judged **not fatal**: it is git's own semantics and limits `.vtignore` `!` in every option. → F1 (document)
- Serious: lossy migration (folder names were case-insensitive equality; `*.` has no gitignore form). → F2
- Serious: Layer 2 lives in `FileValidator`, `FileSystemTraverser:307,352,482-488`, `LegacyConfigAdapter` (also the catch-path fallback), `IVectorStoreConfig`, `PerVectorStoreSettings`; ~100 unit tests. → F3
- Serious: `WatchedFolderService.cs:115-119` reads names. → F4
- Serious: Repomix `--ignore` drops negations; Repomix unions its own files. → F5
- Minor: empty global + presets still throws (`MabDotIgnoreAdapter.cs:67-73`) → F6; raw gitignore box less friendly than lists; JSON schema change.

Fixes: F1 document; F2 matcher built with `MatchFlags.CASEFOLD`, `*.` kept as one special built-in rule; F3 delete Layer 2 code and its tests; F4 watched folders use the matcher; F5 documented difference; F6 empty pattern list is not an error.

Fix check: holds. `MAB.DotIgnore` 3.0.2 (`Configuration/Configuration.csproj:12`) has `IgnoreList(IEnumerable<string>, MatchFlags)` and `CASEFOLD`; `MabDotIgnoreAdapter.cs:78` uses no flags today (case-sensitive): combination with the default flags needs a test. The adapter swallows read/parse errors and fails open (`:61-64, 81-85, 123`): must be surfaced. `IsIgnored` path rooting must be checked per root.

Open flaws left: `*.` special rule means it is not truly one engine; large deletion (~100 tests) in a parity slice; fail-open adapter.

## E. Presets as templates in `.vtignore` — DROPPED

Fatal: contradicts the decisions. D2 keeps profile extras editable (E freezes them); D4's runtime preset layer is gone. Also: a `.vtignore` `!` cannot undo a Layer 2 (global list) exclusion, so D3 fails. Serious: writes into user repos (dirty working trees, read-only and network folders); one `.vtignore` per folder in multi-folder profiles (LogCtx has 3); only the root `.vtignore` is read (`MabDotIgnoreAdapter.cs:32-33`).
