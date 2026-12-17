# 001 — Recent Files bundle

Request (2026-12-17): "ph 1 (Recent Files bundle)". Scope agreed with the user:
"column widths, open with, cleanup, threading, nits; widths only".

Items, taken from `.doc/plans-issues.md`:

- **A. Column widths are not persisted (bug).** Resized columns fall back to the defaults after a restart.
  `RecentFilesView.axaml` hard-codes the widths; Studio never calls `UiStateConfig.Load`/`Save`
  (`Core/Configuration/UiStateConfig.cs`, `RecentFilesColumnWidths`). **Widths only**: font size is out of scope.
- **B. "Open with ..." command** on the Recent Files table (Windows "Choose an app" dialog).
- **C. Cleanup in `RecentFilesOutputManager`.**
  - `BuildOutputPath` drops the dated folder: `datedDir` is never assigned, so it returns a bare file name.
    The only caller (`VecTool.Studio/Services/OutputPathSuggester.cs`) never passes `when` and works around it.
  - `SanitizeFileName` is a weaker third sanitizer: fold into `OutputNaming.SanitizeFileName` (S1 D6).
- **D. Rows built on the UI thread (S4 review F3).** `RecentFilesViewModel.Rebuild` calls `FileExists` per row
  (up to 200) and `ProjectResolver`, which normalizes both paths on every comparison; an unreachable network
  path can freeze the UI. Build rows off the UI thread and post the result; normalize profile roots once per rebuild.
- **E. Nits (S4 review F6, F7).** Dispose replaced `IStorageFile` lists in `RecentFilesView`; await the error
  dialog in `RecentFilesViewModel.AddDroppedFiles` (still fire-and-forget).

Out of scope: font size (A), drag right after a selection change (F5), drop into VS Code, F8/F9 (`WatchedFolderService`).
