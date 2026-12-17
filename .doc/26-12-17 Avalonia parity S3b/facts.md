# Facts — Avalonia parity S3b

## Run Tests today
- Flow (`VecTool.Studio.ViewModels/ActionsViewModel.cs:134-168`): `ISolutionFinder.Find(EffectiveConfig)`; 0 found → "Solution Not Found"; 1 → used silently; >1 → `PickOpenFileAsync` with `solutions[0]` as start. Then a Save dialog for the result `.md`. Nothing is remembered.
- Finder (`Core/Helpers/Configuration.cs:29-...`, wrapped by `VecTool.Studio/Services/SolutionFinder.cs`): for each selected folder and its repo root, walks **upward** and collects `*.sln` in each directory (top level only). Never looks into subfolders. **`.slnx` is not found.**
- Command fixed: `dotnet test "<sln>" --no-restore --verbosity minimal` (`Handlers/TestRunnerHandler.cs:63`). .NET only.
- Live profiles (2026-12-17), what the finder returns:
  - VecTool → `VecTool.sln` (1; `LogCtx/LogCtx.sln` is a submodule below, not found).
  - LogCtx → `LogCtx.sln` (1). Yi → `Yi.sln` (1; `LogCtx/LogCtx.sln` below, not found).
  - Civ6AIExport → **0**: the repo has `AiExporter.slnx` only. Run Tests says "Solution Not Found".
  - AI prompts, Timers-Kotlin (Gradle), WhyThatMove → 0, no .NET.
  - So **no live profile reaches the picker today**: remembering the picked `.sln` saves nothing on current data. The real gaps are `.slnx` and non-.NET projects.

## Include side today
- MD export: no include list. A file is exported when not excluded, not empty, not binary (`Handlers/Traversal/FileValidator.cs:60-95`; binary = `mimeTypes.json` or null-byte sniff).
- `RepomixOptions.Include` exists (`Handlers/RepomixOptions.cs:8`) but only the LLM Handoff Pack uses it, through a temp `--config` JSON (`HandoffPackBuilder.cs:133`, no command-line length limit). `BuildRepomixArguments` has no `--include` (`RepomixHandler.cs:304-337`).
- Exclusion layers (S3a): global (`App.config`) → presets (`%APPDATA%\VecTool\presets\*.json`) → profile extras → project `.gitignore`/`.vtignore`. Lists are applied after the gitignore matcher (`FileSystemTraverser.cs:473-495`); folder entries are name matches.

## Repomix options today
- Two fixed buttons: Repomix (`new RepomixOptions()`) and Repomix Lean (`RepomixOptions.Lean` = compress + remove comments + remove empty lines), `ActionsViewModel.cs:171-176`.
- `RepomixOptions` also has `IncludeDiffs`, `InstructionFilePath`, `ConfigFilePath` (used by Handoff/Overview only).
- Repomix itself also reads `repomix.config.json`, `.repomixignore` in the target folder (the first selected folder).
- Argument length: `--ignore` list only warned about above 6000 chars (backlog).

## Profile storage
- `vectorStoreFolders.json`, `VectorStoreConfig` (`Configuration/VectorStoreConfig/VectorStoreConfig.Core.cs`): `FolderPaths`, `ExcludedFiles`, `ExcludedFolders`, `WatchedFolders`, `Presets`, `SchemaVersion` (2 since S3a). New optional fields are backward compatible (missing = default).
- Saves go through `FolderProfileViewModel.TrySaveAsync` (single owner of the in-memory profiles; a second writer would be overwritten).
- Settings tab (`ExclusionSettingsViewModel`): presets, extras, effective preview, `.vtignore` buttons; Save/Revert per profile.

## Decisions (user, 2026-12-17: "go with your recommendations")
- S1 Run Tests: `.slnx` support + remembered solution per profile (new optional profile field). Per-profile test command (Gradle etc.) → backlog.
- S2 Include filter = per-profile whitelist of file patterns (empty = everything, as today), profile level only (not in presets). (Phase 1b R11: Project Overview was added by S3b; the changes file of Git Changes and DOCX/PDF are not covered.) Applies to MD export (also the MD half of Git Changes), File Size Summary, Repomix/Repomix Lean (`--include`) and Project Overview (added in the spec, spec review R11). Repomix command-line length risk noted.
- S3 Per-project Repomix options: out of S3b, stays in the backlog.
- S4 Branch: S3b starts from `feature/s3a-layered-exclusions` (stacked; S3a not yet on `master`), user 2026-12-17.
