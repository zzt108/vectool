# Backlog — plans and issues

## Open
- app icon should be used in avalonia
- cannot drop file from recent files to VS Code. (maybe a VS Code issue)
- **Selected folders and Watched folders use different duplicate rules.** Selected folders compare the raw path ordinally (`C:\a` and `c:\A\` both allowed); Watched folders normalize and ignore case. Unify them (touches data already on disk). Found in the edit/remove feature, 2026-12-17.
- **"No ignore patterns found" is logged as ERROR and thrown** for folders without `.gitignore`/`.vtignore` patterns (`Configuration/Exclusion/MabDotIgnoreAdapter.cs`). **Expected:** a normal case, not an error. (From S1 Phase 4 review; added 2026-12-17.)
- **Studio Recent Files: font size is not persisted.** **Actual:** a font size set in the Recent Files grid is not restored after an app restart. **Expected:** it is restored. `UiStateConfig.UiState.RecentFilesFontSize` exists (`Core/Configuration/UiStateConfig.cs`) and `UiStateLayoutStore` keeps it on save, but Studio has no font-size control and never reads it yet. (Column widths were done in the Recent Files bundle, 2026-12-17.)
- **Claude Code integration: headless CLI first, then an MCP server (decided 2026-12-16).** Goal: VecTool curates, summarizes and saves tokens for Claude Code (it can already grep, run git and tests itself). Today there is no headless entry point (both `Main`s start a UI) and no `ModelContextProtocol` package.
  - **Step 1, `VecTool.Cli`** (new console project over `Handlers`/`Core`, shared state in `%APPDATA%\VecTool\`): `vectool test --failures-only` (failed tests + short stack trace only; first and most useful command), `vectool git-summary`, `vectool export --profile <name> [--format md|repomix|repomix-lean]`, `vectool handoff`. A user-level skill wraps the CLI (loaded only when used, also usable by hand and in CI).
  - **Step 2, `VecTool.Mcp`** (stdio, official C# SDK `ModelContextProtocol`), calling the same core as the CLI: tools (`run_tests`, `git_summary`, `export_profile`, `handoff`); resources (`profile://<name>`, `selection://current` = files selected in the Studio UI, @-mentionable; needs Studio to persist its selection in `%APPDATA%\VecTool\`); prompts (prompt library exposed as `/mcp__vectool__<name>` slash commands).
  - Later ideas: prompt browser also shows AiPrompts skills and `CLAUDE.md` mirrors; a Claude Code `Stop` hook feeds files Claude edited into the Recent Files list.
- **"Open terminal here" menu.** A menu in Studio that opens PowerShell, Git Bash (git-sh) and similar shells with the working directory set to the current profile's project root. Open questions: which shells to offer (PowerShell 7, Windows PowerShell, cmd, Git Bash, Windows Terminal profiles), detection of installed shells, and which folder counts as "root" when a profile has several selected folders. (Added 2026-12-17.)

## From Avalonia parity S4, Phase 4 (review.md)

- **`WatchedFolderService.Register` saves inside `lock (_gate)` (F2).** The UI thread takes the same lock on profile changes, so a slow disk stalls the UI for one save. Register outside the lock, keeping the "not cancelled" check atomic.
- **Drag out right after a selection change does nothing (F5).** Storage files are resolved asynchronously; a drag before that finishes finds an empty cache. Retry on the next pointer move, or accept.
- **Nits (F8-F9):** dispose `FolderState.Cancellation` in `WatchedFolderService`; watched-folder rollback after a profile switch during the save edits the other profile's view list. (F6 and F7, `IStorageFile` disposal and the awaited error dialog, were done in the Recent Files bundle, 2026-12-17.)
- **Test gap:** the `null` and `[]` cases of `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` run the same input, so the `FolderPaths == null` branch is not exercised (Stale MDHandler tests review F1; added 2026-12-17).

## From Avalonia parity S3a (done 2026-12-17) - follow-ups

- **S3b:** done 2026-12-17 (include filter, remembered test solution); see the section below.
- **Editable global list:** the global exclusions still live in `App.config` (read-only in the Settings tab). Move them to an editable file with a UI.
- **`LegacyConfigAdapter.LoadFromRoot` fallback:** it reloads `FromAppConfig()` and so ignores presets and extras; harmless in Studio (not on the action path) but a trap for new callers.
- **Repomix argument length:** the joined `--ignore` list is only logged and warned about above 6000 chars (Windows limit 8191). Fallback idea: write a Repomix config file with the ignore list.
- **Presets are read per profile, not once per snapshot** in `WatchedFolderService.QueueSnapshot` (small files, no cache by design); add a per-call cache if profile counts grow.

## From Avalonia parity S3b (done 2026-12-17) - follow-ups

- **Per-project test command:** Run Tests always uses `dotnet test`; Gradle and other runners need a per-project command.
- **Per-project Repomix options:** compress, remove comments and the like are still global per action.
- **Path patterns in the include list:** only file-name patterns work (`*.cs`); `src/**/*.cs` is skipped for Repomix and never matches in the Markdown export.
- **Repomix temp config file** for long `--ignore` / `--include` lists (the command line is warned about above 6000 chars, Windows limit 8191).
- **Include patterns in presets:** the include list is per profile only.
- **Two Studio instances overwrite each other's profiles (found in the S3b manual check, 2026-12-17):** every save writes the whole `vectorStoreFolders.json` from the instance's memory, so an older instance silently undoes the other one's changes (a new profile's folders and include list were lost). Options: single-instance guard, or reload and merge before saving, or a file-changed check.
- **Studio UX polish (found in the S3b manual check, 2026-12-17):**
  - Keyboard shortcuts (Ctrl+M/G/F/T/R) do not fire: `MainWindow.axaml:25-30` sets `HotKey` on `MenuItem`s inside a closed sub-menu (likely not registered until the menu opens). Fix idea: `Window.KeyBindings` bound to the same commands.
  - Long paths are cut off (Settings "Test solution" row, selected folders): add `ToolTip.Tip` with the full path.
  - Export menu items have no explanation: a short `ToolTip.Tip` per action saying what it produces.

## From Avalonia parity S3 (skipped 2026-12-16, built as S3a 2026-12-17)

- **Working Settings tab in Studio (per-profile excluded files/folders).** Also covers the request "should be possible to specify ignored folders in a project" (merged 2026-12-17). The model works (`PerVectorStoreSettings`: `From`, `Save`, 18 unit tests) and exports use the profile's `ExcludedFiles`/`ExcludedFolders`. Proposal: `SettingsViewModel` over `PerVectorStoreSettings` + `IProfileStore`, editing the currently selected profile (no second combo); inherit checkbox enables/disables the list; Save; Reset. Open: Reset meaning (discard edits vs back to global), inherit is inferred (list equals `App.config` global list), so a later `App.config` change makes an inherited profile look custom (a stored flag would change the JSON shape). `MainWindow.axaml` already has a `TabControl` (Recent Files, Main) to add the tab to.



## Done

- **Recent Files bundle (2026-12-17):** column widths are remembered (`UiStateLayoutStore`), "Open with..." on recent files, `RecentFilesOutputManager.BuildOutputPath` returns a sanitized name via `OutputNaming.SanitizeFileName` (own sanitizer removed), rows built without blocking the UI thread on network paths (`IBackgroundRunner`, network cache), `IStorageFile` lists disposed (F6), awaited error dialog in `AddDroppedFilesAsync` (F7).
- **MD export finds 0 files when the app is started from another working directory (2026-12-15).** `MimeTypeProvider` resolved its JSON config against the current directory and `FileValidator.IsFileValid` swallowed the exception. Fixed in Avalonia S1 (`AppContext.BaseDirectory`, `IsFileValid` logs, test `MimeTypeProviderWorkingDirTests`); real-app re-run passed (`.doc/26-12-15 Avalonia parity/manual-check.md`, "Markdown export completed. 3 files").
- S1 D5, save-with-rollback helper in `FolderProfileViewModel`: done as `TrySaveAsync`.
- **`UnitTests` were still set up as a WinForms test project (Remove OaiUI F4, 2026-12-17).** Now `net10.0`, no STA apartment, fixtures run in parallel (3/3 green, 8-10 s instead of 17-18 s).
- **No test for the version scheme (Remove OaiUI F5, 2026-12-17).** Added `VecTool.Studio.Tests/VersioningShapeTests.cs`.
