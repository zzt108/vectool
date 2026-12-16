# Avalonia parity S4 — Recent Files tab

Slice S4 of `.doc/26-12-15 Avalonia parity/spec.md` (S3 settings skipped, parked in `.doc/plans-issues.md`).

## Request (user, 2026-12-16)

- Recent Files tab in Studio, parity with WinForms `OaiUI/RecentFiles/RecentFilesPanel*`.
- The Recent Files tab was the main window in WinForms: used ~90% of the time.
- A project (profile) can have folders that are only watched for generated files (e.g. `.doc`), not exported. Files found there appear in the list.
- The list needs a Project column and a filter by project.
- The profile must be able to mark such watch-only folders.

## Decisions (Phase 1)

- **8a A — scope:** list (File, Type, Size, Generated; type colours; missing file grey + italic), filter, Refresh, sort by value (fixes the WinForms text sort), context menu (Open, Show in Explorer, Copy path, Remove), drag out, drop in, refresh after actions. Out: column width / font size persistence (`UiStateConfig`).
- **8b A — placement:** `TabControl` in the main window (Main, Recent Files; S5 adds Prompts).
- **8c A+C — refresh:** `ActionRunner` refreshes the list after a successful action, plus a working `FileSystemWatcher` on the profiles' watched folders.

- **11a A** — separate `WatchedFolders` list in the profile. **11b A** — project computed from folders, not stored. **11c A** — `recentFilesMaxCount` 200 in Studio.
- **14a** no Example Mapping (plain NUnit). **14b** yes: `Avalonia.Controls.DataGrid` 11.3.10. **14c** Phase 1b in a subagent.
- **15:** scan watched folders at startup (and when a folder is added); double-click opens the file.

## WinForms facts found

- Sort compares display text (Size sorts wrong).
- Drop in registers files with empty `sourceFolders` (`GetCurrentVectorStoreSourceFolders` always returns empty).
- `FileSystemWatcher` is dead code: `watchPath` is never passed.
- Context menu acts on the first selected row only; multi-select is used by drag out.
- `RecentFilesControl.cs` seems unused.
- List limits: `recentFilesMaxCount` 30, `recentFilesRetentionDays` 15 (both apps' `App.config`), same `recentFiles.json` shared by both apps.
