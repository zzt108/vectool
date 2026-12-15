# 001 — Avalonia UI feature parity with the WinForms UI

## Request (2026-12-15)

"Induljon itt a Phase 1 arra, hogy az Avalonia UI tudja mindazt, amit a WinForms UI."
Goal: `VecTool.Studio` (Avalonia) can do everything `OaiUI` (WinForms) can.

## Parity inventory (measured on `master` @ 17d63f0)

| Area | WinForms (`OaiUI`) | Avalonia (`VecTool.Studio`) |
|---|---|---|
| Folder profile ("vector store") select / create | Main tab: combo, new name + Create, `VectorStoreConfig` in `vectorStoreFolders.json` | missing |
| Folder selection | Main tab: "Select Folders...", list box; last selection restored (`LastSelectionService`) | `Environment.CurrentDirectory` stub |
| Convert to MD | SaveFileDialog → `MDHandler` | works, but output path fixed to `%TEMP%`, folder = current dir |
| Get Git Changes | SaveFileDialog, overwrite confirm → `GitChangesHandler` | stub message |
| File Size Summary | SaveFileDialog → `FileSizeSummaryHandler` | stub message |
| Run Tests | find/pick `.sln` (OpenFileDialog), SaveFileDialog → test runner | missing |
| Export to Repomix / Repomix Export (Lean) | `RepomixHandler`, `RepomixInstallHelpForm` when npx/repomix missing | missing |
| LLM Handoff Pack / LLM Project Overview | `HandoffPackBuilder`, FolderBrowserDialog | missing |
| Settings tab | per-profile excluded folders/files, inherit flags, Save/Reset (`PerVectorStoreSettings`) | missing |
| Recent Files tab | list, filter, context menu (open, open folder, copy path, remove), drag-out (FileDrop), drop-in | `NoopRecentFilesManager` |
| Prompts tab | browse/search/filter prompt library, New/Edit/Copy/Git/Rename (`PromptRenameForm`), Refresh | missing |
| Status bar + progress | `ProgressPanel` / `ProgressManager` | works (`AvaloniaUserInterface` events) |
| Messages / dialogs | MessageBox | TODO (log only) |
| About | `AboutForm` with version info | message text only |
| Exit | yes | yes |

Earlier Avalonia plans: `.doc/plans/PLAN-VECTOOL-4-81-P02.md`, `.doc/plans/PLAN-VECTOOL-4-81-ui-avalonia-diagrams.md`.
