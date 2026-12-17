# Backlog — plans and issues

## Open

*   app icon should be used in avalonia
*   cannot drop file from recent files to VS Code. (maybe a VS Code issue)
*   **Selected folders and Watched folders use different duplicate rules.** Selected folders compare the raw path ordinally (`C:\a` and `c:\A\` both allowed); Watched folders normalize and ignore case. Unify them (touches data already on disk). Found in the edit/remove feature, 2026-12-17.
*   there should be an open with ... command on recent files table
*   `**RecentFilesOutputManager.BuildOutputPath**` **returns a bare file name without a date** (no folder). Studio works around it in `OutputPathSuggester`. Cause (2026-12-17): `datedDir` is never assigned; with `when` set, `EnsureDatedDirectory` creates the folder but its path is discarded.
*   **"No ignore patterns found" is logged as ERROR and thrown** for folders without `.gitignore`/`.vtignore` patterns (`Configuration/Exclusion/MabDotIgnoreAdapter.cs`). **Expected:** a normal case, not an error. (From S1 Phase 4 review; added 2026-12-17.)
*   **Studio Recent Files: column widths and font size are not persisted (bug).** **Actual:** resized columns fall back to the defaults after an app restart. **Expected:** widths (and font size) are restored. Cause: `RecentFilesView.axaml` hard-codes the widths and Studio never calls `UiStateConfig.Load`/`Save`, which already has `RecentFilesColumnWidths` and `RecentFilesFontSize` (`Core/Configuration/UiStateConfig.cs`). Out of scope in S4 (2026-12-16). (Column widths reported as a bug 26-12-17, no feature in progress.)
*   **Claude Code integration: headless CLI first, then an MCP server (decided 2026-12-16).** Goal: VecTool curates, summarizes and saves tokens for Claude Code (it can already grep, run git and tests itself). Today there is no headless entry point (both `Main`s start a UI) and no `ModelContextProtocol` package.
    *   **Step 1,** `**VecTool.Cli**` (new console project over `Handlers`/`Core`, shared state in `%APPDATA%\VecTool\`): `vectool test --failures-only` (failed tests + short stack trace only; first and most useful command), `vectool git-summary`, `vectool export --profile <name> [--format md|repomix|repomix-lean]`, `vectool handoff`. A user-level skill wraps the CLI (loaded only when used, also usable by hand and in CI).
    *   **Step 2,** `**VecTool.Mcp**` (stdio, official C# SDK `ModelContextProtocol`), calling the same core as the CLI: tools (`run_tests`, `git_summary`, `export_profile`, `handoff`); resources (`profile://<name>`, `selection://current` = files selected in the Studio UI, @-mentionable; needs Studio to persist its selection in `%APPDATA%\VecTool\`); prompts (prompt library exposed as `/mcp__vectool__<name>` slash commands).
    *   Later ideas: prompt browser also shows AiPrompts skills and `CLAUDE.md` mirrors; a Claude Code `Stop` hook feeds files Claude edited into the Recent Files list.

## From Avalonia parity S4, Phase 4 (review.md)

*   **Recent files rows built on the UI thread (F3).** `RecentFilesViewModel.Rebuild` calls `FileExists` per row (up to 200) and `ProjectResolver`, which normalizes both paths on every comparison; an unreachable network path can freeze the UI. Build rows off the UI thread and post the result; normalize profile roots once per rebuild.
*   `**WatchedFolderService.Register**` **saves inside** `**lock (_gate)**` **(F2).** The UI thread takes the same lock on profile changes, so a slow disk stalls the UI for one save. Register outside the lock, keeping the "not cancelled" check atomic.
*   **Drag out right after a selection change does nothing (F5).** Storage files are resolved asynchronously; a drag before that finishes finds an empty cache. Retry on the next pointer move, or accept.
*   **Nits (F6-F9):** dispose replaced `IStorageFile` lists in `RecentFilesView`; await the error dialog in `RecentFilesViewModel.AddDroppedFiles` (still fire-and-forget; the `TimeProvider` part of F7 is done, S4 D1); dispose `FolderState.Cancellation` in `WatchedFolderService`; watched-folder rollback after a profile switch during the save edits the other profile's view list.
*   **Test gap:** the `null` and `[]` cases of `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` run the same input, so the `FolderPaths == null` branch is not exercised (Stale MDHandler tests review F1; added 2026-12-17).

## From Avalonia parity S3 (skipped 2026-12-16)

*   **Working Settings tab in Studio (per-profile excluded files/folders).** Also covers the request "should be possible to specify ignored folders in a project" (merged 2026-12-17). The model works (`PerVectorStoreSettings`: `From`, `Save`, 18 unit tests) and exports use the profile's `ExcludedFiles`/`ExcludedFolders`. Proposal: `SettingsViewModel` over `PerVectorStoreSettings` + `IProfileStore`, editing the currently selected profile (no second combo); inherit checkbox enables/disables the list; Save; Reset. Open: Reset meaning (discard edits vs back to global), inherit is inferred (list equals `App.config` global list), so a later `App.config` change makes an inherited profile look custom (a stored flag would change the JSON shape). `MainWindow.axaml` already has a `TabControl` (Recent Files, Main) to add the tab to.

## From Avalonia parity S1, Phase 6 (dry-solid.md)

*   `RecentFilesOutputManager.SanitizeFileName` is a weaker third sanitizer: fold into `OutputNaming.SanitizeFileName` (D6).

## Done

*   **MD export finds 0 files when the app is started from another working directory (2026-12-15).** `MimeTypeProvider` resolved its JSON config against the current directory and `FileValidator.IsFileValid` swallowed the exception. Fixed in Avalonia S1 (`AppContext.BaseDirectory`, `IsFileValid` logs, test `MimeTypeProviderWorkingDirTests`); real-app re-run passed (`.doc/26-12-15 Avalonia parity/manual-check.md`, "Markdown export completed. 3 files").
*   S1 D5, save-with-rollback helper in `FolderProfileViewModel`: done as `TrySaveAsync`.
*   `**UnitTests**` **were still set up as a WinForms test project (Remove OaiUI F4, 2026-12-17).** Now `net10.0`, no STA apartment, fixtures run in parallel (3/3 green, 8-10 s instead of 17-18 s).
*   **No test for the version scheme (Remove OaiUI F5, 2026-12-17).** Added `VecTool.Studio.Tests/VersioningShapeTests.cs`.