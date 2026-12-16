# Backlog — plans and issues

## Open
- remove from recent list is not working on multi-row selection (both UIs: WinForms `RecentFilesPanel.ContextMenu.cs` takes `SelectedItems[0]`; Studio `RecentFilesViewModel.RunOnSelectedAsync` uses `SelectedItem` only, though `SelectedRows` exists)
- there should be an open with ... command on recent files table
- **`RecentFilesOutputManager.BuildOutputPath` returns a bare file name without a date** (no folder), so WinForms' save dialog starts in the working directory. Studio works around it in `OutputPathSuggester`. Cause (2026-12-17): `datedDir` is never assigned; with `when` set, `EnsureDatedDirectory` creates the folder but its path is discarded.
- **Recent files entry has `fileSizeBytes: 0`** after an MD export (seen in the same check). Likely cause (2026-12-17, not proven): `MDHandler` registers the file inside the `streamWriter` block, before the flush, so `FileInfo.Length` is 0; the other handlers register after the file is closed.
- **`VecTool.Studio` NU1903: `Tmds.DBus.Protocol 0.21.2` (transitive via Avalonia) has a known high-severity advisory (GHSA-xrw6-gwf8-vvr9).** Bump Avalonia or pin a fixed version (found in S2 review, F5).
- **Studio Recent Files: persist column widths and font size** (WinForms has `UiStateConfig` for its list). Out of scope in S4 (2026-12-16).
- **Claude Code integration: headless CLI first, then an MCP server (decided 2026-12-16).** Goal: VecTool curates, summarizes and saves tokens for Claude Code (it can already grep, run git and tests itself). Today there is no headless entry point (both `Main`s start a UI) and no `ModelContextProtocol` package.
  - **Step 1, `VecTool.Cli`** (new console project over `Handlers`/`Core`, shared state in `%APPDATA%\VecTool\`): `vectool test --failures-only` (failed tests + short stack trace only; first and most useful command), `vectool git-summary`, `vectool export --profile <name> [--format md|repomix|repomix-lean]`, `vectool handoff`. A user-level skill wraps the CLI (loaded only when used, also usable by hand and in CI).
  - **Step 2, `VecTool.Mcp`** (stdio, official C# SDK `ModelContextProtocol`), calling the same core as the CLI: tools (`run_tests`, `git_summary`, `export_profile`, `handoff`); resources (`profile://<name>`, `selection://current` = files selected in the Studio UI, @-mentionable; needs Studio to persist its selection in `%APPDATA%\VecTool\`); prompts (prompt library exposed as `/mcp__vectool__<name>` slash commands).
  - Later ideas: prompt browser also shows AiPrompts skills and `CLAUDE.md` mirrors; a Claude Code `Stop` hook feeds files Claude edited into the Recent Files list.

## From Remove OaiUI, Phase 4 (review.md, 2026-12-17)

- **`UnitTests` still run as a WinForms test project (F4).** `UnitTests.csproj` targets `net10.0-windows7.0`, `AssemblyAttributes.cs` forces STA and a single worker, `.doc/TESTING.md` still mentions WinForms STA tests. The WinForms drag-drop tests that needed this are gone. Try `net10.0` + default apartment + parallel workers; keep the change only if the suite stays green.
- **No test for the version scheme (F5).** The deleted `UnitTests/Versioning/*` tests loaded the removed `VecTool.UI` assembly. Add a shape test against `VecTool.Studio`'s FileVersion/InformationalVersion (`Directory.Build.props`: `{Major}.{PlanId}.{PlanPhase*1000+DayOfYear}.{HHmm}`).

## From Avalonia parity S4, Phase 4 (review.md)

- **Recent files rows built on the UI thread (F3).** `RecentFilesViewModel.Rebuild` calls `FileExists` per row (up to 200) and `ProjectResolver`, which normalizes both paths on every comparison; an unreachable network path can freeze the UI. Build rows off the UI thread and post the result; normalize profile roots once per rebuild.
- **`WatchedFolderService.Register` saves inside `lock (_gate)` (F2).** The UI thread takes the same lock on profile changes, so a slow disk stalls the UI for one save. Register outside the lock, keeping the "not cancelled" check atomic.
- **Drag out right after a selection change does nothing (F5).** Storage files are resolved asynchronously; a drag before that finishes finds an empty cache. Retry on the next pointer move, or accept.
- **Nits (F6-F9):** dispose replaced `IStorageFile` lists in `RecentFilesView`; await the error dialog in `RecentFilesViewModel.AddDroppedFiles` (still fire-and-forget; `TimeProvider` done in S4 D1); dispose `FolderState.Cancellation` in `WatchedFolderService`; watched-folder rollback after a profile switch during the save edits the other profile's view list.

## From Avalonia parity S3 (skipped 2026-12-16)

- **Working Settings tab in Studio (per-profile excluded files/folders).** Also covers the request "should be possible to specify ignored folders in a project" (merged 2026-12-17). The WinForms Settings tab is dead UI: Save/Reset have no `Click` handler, the profile combo's `SelectedIndexChanged` is not wired, `SettingsTabLoadSelection` is never called. The model works (`PerVectorStoreSettings`: `From`, `Save`, 18 unit tests) and exports use the profile's `ExcludedFiles`/`ExcludedFolders`. Proposal: `SettingsViewModel` over `PerVectorStoreSettings` + `IProfileStore`, editing the currently selected profile (no second combo); inherit checkbox enables/disables the list; Save; Reset. Open: Reset meaning (discard edits vs back to global), inherit is inferred (list equals `App.config` global list), so a later `App.config` change makes an inherited profile look custom (a stored flag would change the JSON shape shared with WinForms). Studio has no `TabControl` yet.

## From Avalonia parity S1, Phase 6 (dry-solid.md)

- WinForms `MainForm` still has its own `SanitizeFileName` and `GetCurrentBranchNameAsync` (5 call sites in `MainForm.MenuActions.cs`): switch to the shared class from T23 (D1).
- `GetTotalFolders` exists in `ShellUiSink` and `WinFormsUserInterface`: move into `Handlers` when S2 adds a third copy (D3). S2 outcome: no third copy was needed (progress counting stays in `ShellUiSink`), so D3 stays open.
- `RecentFilesOutputManager.SanitizeFileName` is a weaker third sanitizer: fold into the shared one (D6).
- WinForms `MainForm.GetCurrentBranchNameAsync` falls back to `AppDomain.CurrentDomain.BaseDirectory` (VecTool's own repo) when the profile folders are missing or hold no repo, so file names carry VecTool's branch. Fixed in `OutputNaming` (returns `unknown`); adopt it with the D1 switch above.

## Done

- **MD export finds 0 files when the app is started from another working directory (2026-12-15).** `MimeTypeProvider` resolved its JSON config against the current directory and `FileValidator.IsFileValid` swallowed the exception. Fixed in Avalonia S1 (`AppContext.BaseDirectory`, `IsFileValid` logs, test `MimeTypeProviderWorkingDirTests`); real-app re-run passed (`.doc/26-12-15 Avalonia parity/manual-check.md`, "Markdown export completed. 3 files").
- S1 D5, save-with-rollback helper in `FolderProfileViewModel`: done as `TrySaveAsync`.
