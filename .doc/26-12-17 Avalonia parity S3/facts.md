# Facts — Avalonia parity S3 (Settings tab)

## Requirements
- Parity slice S3 (`.doc/26-12-15 Avalonia parity/spec.md:15`): "Settings tab: per-profile excluded folders/files, inherit flags, Save/Reset". Outline (:151): "`SettingsViewModel` over `PerVectorStoreSettings`; profile combo shared with `FolderProfileViewModel`".
- Backlog (`.doc/plans-issues.md:23`): "Working Settings tab in Studio (per-profile excluded files/folders). Also covers the request 'should be possible to specify ignored folders in a project'." Open there: Reset meaning (discard edits vs back to global); inherit is inferred, so an `App.config` change makes an inherited profile look custom; a stored flag would change the JSON shape.

## What WinForms really had (git `925d5ba^:OaiUI/MainForm/MainForm.SettingsTab.cs`)
- Load only: combo of profile names, `PerVectorStoreSettings.From(name, global, per)`, two inherit checkboxes (inverse of `UseCustom*`), two multi-line text boxes (one pattern per line), text box disabled while inherited.
- No Save or Reset handler exists anywhere in OaiUI history (`git grep` finds no `PerVectorStoreSettings.Save` caller). Parity = load-only; Save/Reset would be new.

## Model (`Configuration/VectorStoreConfig/PerVectorStoreSettings.cs`)
- `From(name, global, per)`: `UseCustom*` = per list differs from global list (order and case ignored); `per == null` → inherit.
- `ToEffectiveVectorStoreConfig` / `Save(all, settings, global)`: writes the **effective** list into the profile (global list copied in when inherited). No inherit flag is stored.
- 18 unit tests exist for it.

## Storage and data on disk
- Profiles: `%APPDATA%\VecTool\vectorStoreFolders.json`, `Dictionary<string, VectorStoreConfig>`, each with `FolderPaths`, `ExcludedFiles`, `ExcludedFolders` (`VectorStoreConfig.Core.cs:11-12`).
- `LoadAll` returns the JSON as is: no merge with `App.config` (`VectorStoreConfig.Persistence.cs:65-89`).
- New profile = `IProfileStore.CreateDefault()` = `VectorStoreConfig.FromAppConfig()` (`VecTool.Studio/Services/ProfileStore.cs`): the global lists are **copied** into the profile at creation. A later `App.config` change never reaches an existing profile.
- Global lists (`VecTool.Studio/App.config:5-6`): 10 file patterns, 16 folder names.
- Live data (2026-12-17), files/folders per profile: VecTool 5/9, AI prompts 5/16, LogCtx 5/16, Yi 5/17, Timers-Kotlin 9/16, others 10/16. So under the inferred rule 5 of 9 profiles would show as "custom" though nobody customized them (old snapshots).

## How exclusions apply at export (`Handlers/Traversal/FileSystemTraverser.cs:476-495`)
- Layer 1: `.gitignore` + `.vtignore` in the selected folder's root, gitignore syntax (`Configuration/Exclusion/MabDotIgnoreAdapter.cs:32-60`). `.vtignore` is documented in `.doc/USER_GUIDE.md:107` as the per-project override. Missing both → logged as ERROR and thrown (backlog item, `plans-issues.md:7`).
- Layer 2: the profile's `ExcludedFolders` (folder-name equality, case-insensitive, in `ShouldIncludeDirectory`) and `ExcludedFiles` (wildcards, `*.` = no extension; `VectorStoreConfig.Filtering.cs:29-73`).
- So a per-project ignore already exists today as a file (`.vtignore`), but nothing in the UI shows or edits it.

## Redesign request (user, 2026-12-17)
> "let's redesign the whole feature.
> * different projects may use different prog languages with included/ignored files.
> * global settings might be inherited.
> * IIRC .vtignore could do something similar.
> * what might be worth to configure on project level?"

## Decisions (user, 2026-12-17: "go with your recommendations")
- Layered, additive model: global → language presets → profile extras → project `.vtignore`; effective set = union; no inherit checkbox.
- D1 Presets live in editable files under `%APPDATA%\VecTool\`, seeded from built-ins shipped with the app on first start.
- D2 Profile list stays, as "extras" only; one-time migration strips entries already in global or the profile's presets from the 9 existing snapshots.
- D3 Un-exclude (`!pattern`) only in `.vtignore` (gitignore syntax), not in the list layers. It negates only `.gitignore`/`.vtignore` lines; it cannot un-exclude a list entry (lists run after the matcher, `FileSystemTraverser.cs:473-486`; spec review R3).
- D4 Slicing: **S3a** = layers, presets, migration, Settings tab, same effective rules for Repomix. **S3b** = include filter, remembered `.sln` for Run Tests. Backlog: per-project Repomix options.
- D5 Preset choice: detection (e.g. `*.csproj` → .NET, `build.gradle.kts` → Kotlin) only suggests; the saved choice is manual.
- Same effective rules for every export (MD, Repomix, File Size Summary, Handoff, Project Overview). Today handoff/overview pass `null` config to Repomix (`HandoffPackBuilder.cs:137,167`; spec review R4).

## Other things a project could configure (today's state)
- **Include side:** there is no include list. A file is exported when it is not excluded, not empty, and not binary (`Handlers/Traversal/FileValidator.cs:70-90`). Binary = extension mapped to `application/binary` in `Utils/Config/mimeTypes.json` (~37 extensions, shipped with the app); unknown extension → content sniff of the first 8 KB for null bytes (`FileValidator.cs:108-130`).
- **Global exclusion list mixes languages:** `.dart_tool, ephemeral, .gradle` (Flutter/Android) next to `obj, bin, x64, packages` (.NET) and `.idea, .vs` (IDEs), all applied to every profile.
- **Repomix ignores VecTool's exclusions:** args are built from `RepomixOptions` (`Compress`, `RemoveComments`, `RemoveEmptyLines`, `IncludeDiffs`, `ConfigFilePath`, `InstructionFilePath`); `Handlers/RepomixHandler.cs:331` "TODO: map VectorStoreConfig exclusions to repomix --ignore patterns". Repomix itself reads `.gitignore`, `.repomixignore` and `repomix.config.json` from the target folder. So MD export and Repomix export can contain different files today. Only two fixed presets exist (normal, `RepomixOptions.Lean`).
- **Run Tests:** the solution is picked by file dialog on each run (`VecTool.Studio.ViewModels/ActionsViewModel.cs:149`), not remembered per project; command is fixed `dotnet test "<sln>" --no-restore --verbosity minimal` (`Handlers/TestRunnerHandler.cs:63`): .NET only.
- **Git changes:** one global prompt key `gitAiPrompt` (`Handlers/GitChangesHandler.cs:28`).
- **Output:** global `recentFilesOutputPath` (Generated folder), name `{profile}_{branch}`.

## Profile vs project
- A profile is a named group of folders; most have one folder (7 of 9), `LogCtx` has 3 (`LogCtx`, `LogCtxShared`, `SeriLogShared`), the test profile has 2.
- `C:\Git\vectool` and `C:\Git\AiPrompts` both have a `.gitignore` and a `.vtignore` today.

## Studio today
- `MainWindow.axaml:59-93`: `TabControl` with tabs "Recent Files" and "Main".
- `FolderProfileViewModel` (440 lines) owns the in-memory `_all` dictionary (`AllProfiles`, `ProfilesChanged`, `CurrentConfig`) and saves through `IProfileStore.SaveAll` with rollback (`TrySaveAsync`). A second component that does its own `LoadAll`/`SaveAll` would be overwritten by the next folder save from `_all`.
- `WatchedFolderService` and `RecentFilesViewModel` already depend on `FolderProfileViewModel` for profiles (S4 dry-solid S3, not taken).
- Seams available: `IDialogService` (message, confirm, pickers), `IProfileStore`, `IShellService` (open file/folder).
- Tests: NUnit 4 + Shouldly + NSubstitute in `VecTool.Studio.Tests` (references ViewModels only). No Example Mapping / Reqnroll yet.
