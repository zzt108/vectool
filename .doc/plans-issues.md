# Backlog — plans and issues

## Open

- **MD export finds 0 files when the app is started from another working directory (2026-12-15).** Root cause found: `Utils/MimeTypeProvider.cs` loads `Config\mimeTypes.json`, `newExtensions.json`, `mdTags.json` relative to the current directory. `dotnet run` from the repo root makes the static constructor throw; `FileValidator.IsFileValid` swallows the exception (`catch { return false; }`) and every file looks "invalid or binary" (Studio Trace log: "Invalid or binary file" ×3). Unit tests pass because the test host's working directory is the bin folder. Fix: resolve the paths against `AppContext.BaseDirectory`; also log instead of swallowing in `IsFileValid`. **Fixed in the Avalonia S1 branch** (`MimeTypeProvider` uses `AppContext.BaseDirectory`, `IsFileValid` logs; test `MimeTypeProviderWorkingDirTests`); real-app re-run pending.
- **`RecentFilesOutputManager.BuildOutputPath` returns a bare file name without a date** (no folder), so WinForms' save dialog starts in the working directory. Studio works around it in `OutputPathSuggester`.
- **Recent files entry has `fileSizeBytes: 0`** after an MD export (seen in the same check).
- **`VecTool.Studio` NU1903: `Tmds.DBus.Protocol 0.21.2` (transitive via Avalonia) has a known high-severity advisory (GHSA-xrw6-gwf8-vvr9).** Bump Avalonia or pin a fixed version (found in S2 review, F5).
- **Studio Recent Files: persist column widths and font size** (WinForms has `UiStateConfig` for its list). Out of scope in S4 (2026-12-16).

## From Avalonia parity S4, Phase 4 (review.md)

- **Recent files rows built on the UI thread (F3).** `RecentFilesViewModel.Rebuild` calls `FileExists` per row (up to 200) and `ProjectResolver`, which normalizes both paths on every comparison; an unreachable network path can freeze the UI. Build rows off the UI thread and post the result; normalize profile roots once per rebuild.
- **`WatchedFolderService.Register` saves inside `lock (_gate)` (F2).** The UI thread takes the same lock on profile changes, so a slow disk stalls the UI for one save. Register outside the lock, keeping the "not cancelled" check atomic.
- **Drag out right after a selection change does nothing (F5).** Storage files are resolved asynchronously; a drag before that finishes finds an empty cache. Retry on the next pointer move, or accept.
- **Nits (F6-F9):** dispose replaced `IStorageFile` lists in `RecentFilesView`; inject `TimeProvider` into `RecentFilesViewModel.AddDroppedFiles` (and await its error dialog); dispose `FolderState.Cancellation` in `WatchedFolderService`; watched-folder rollback after a profile switch during the save edits the other profile's view list.

## From Avalonia parity S3 (skipped 2026-12-16)

- **Working Settings tab in Studio (per-profile excluded files/folders).** The WinForms Settings tab is dead UI: Save/Reset have no `Click` handler, the profile combo's `SelectedIndexChanged` is not wired, `SettingsTabLoadSelection` is never called. The model works (`PerVectorStoreSettings`: `From`, `Save`, 18 unit tests) and exports use the profile's `ExcludedFiles`/`ExcludedFolders`. Proposal: `SettingsViewModel` over `PerVectorStoreSettings` + `IProfileStore`, editing the currently selected profile (no second combo); inherit checkbox enables/disables the list; Save; Reset. Open: Reset meaning (discard edits vs back to global), inherit is inferred (list equals `App.config` global list), so a later `App.config` change makes an inherited profile look custom (a stored flag would change the JSON shape shared with WinForms). Studio has no `TabControl` yet.

## From Avalonia parity S1, Phase 6 (dry-solid.md)

- WinForms `MainForm` still has its own `SanitizeFileName` and `GetCurrentBranchNameAsync` (5 call sites in `MainForm.MenuActions.cs`): switch to the shared class from T23 (D1).
- `GetTotalFolders` exists in `ShellUiSink` and `WinFormsUserInterface`: move into `Handlers` when S2 adds a third copy (D3). S2 outcome: no third copy was needed (progress counting stays in `ShellUiSink`), so D3 stays open.
- Save-with-rollback in `FolderProfileViewModel`: extract a helper at the third profile action (D5).
- `RecentFilesOutputManager.SanitizeFileName` is a weaker third sanitizer: fold into the shared one (D6).
- WinForms `MainForm.GetCurrentBranchNameAsync` falls back to `AppDomain.CurrentDomain.BaseDirectory` (VecTool's own repo) when the profile folders are missing or hold no repo, so file names carry VecTool's branch. Fixed in `OutputNaming` (returns `unknown`); adopt it with the D1 switch above.
