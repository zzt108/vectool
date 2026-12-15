# QA Review — Avalonia parity, slice S1 (Phase 4)

Scope: `git diff master...HEAD` (commit `23d4e92`, branch `feature/avalonia-parity-s1`, 1 commit ahead of `gitHUB`, not pushed) against `spec.md` and `todo.md`. Reviewed 2026-12-15.

## 1. Summary & verdict

**Verdict: ready after one fix.** The code matches the spec. Build is green and the new tests pass (24/24 in `VecTool.Studio.Tests`). The guided manual check ran and passed. One finding must be fixed before the push: the commit contains a stray, machine-specific file (Q1). The rest are low-severity notes and documentation fixes.

Build + tests (`dotnet test VecTool.sln`, 2026-12-15):

| Assembly | Result |
|---|---|
| `VecTool.Studio.Tests` | 24 pass |
| `UnitTests` | 494 pass, 5 fail, 3 skipped (baseline 486 pass, so +8 new tests, 0 new failures) |
| `Export.Docx.Tests` / `Export.Pdf.Tests` | 3 + 3 pass |

The 5 failures are pre-existing, but not the set CLAUDE.md describes: 3 are in `MarkdownExportHandlerMockTests` (`ExportSelectedFolders_InvalidInput_*` ×2, `ExportSelectedFolders_UpdatesUiProgress`), and 2 are in `ConvertSelectedFoldersToMDTests` (`*_MultipleFolders_*`, `*_WithSubfolders_*`). The latter 2 fail on `master` too (checked in a temporary `master` worktree), so this branch adds no failures (Q2).

**Guided manual check:** ran with the user on 2026-12-15 (`manual-check.md`), verdict passed. It found two problems, both fixed in this branch and re-checked: the save dialog opened in the working directory instead of the Generated folder (fix: `OutputPathSuggester`), and exports had 0 files because `MimeTypeProvider` read its JSON relative to the current directory (fix: `AppContext.BaseDirectory`). Open from the check: `fileSizeBytes` is 0 in `recentFiles.json` (backlog), and the cleanup of the test profile and the `user-settings.json` restore is still up to the user.

## 2. Spec compliance checklist

| Spec item | Status |
|---|---|
| §2 New `VecTool.Studio.ViewModels` (net10.0, CommunityToolkit.Mvvm, no Avalonia) | ok |
| §2 New `VecTool.Studio.Tests`, references only ViewModels | ok |
| §2 Moved `LastSelectionService`, `PerVectorStoreSettings`; callers updated | ok |
| §2 `ConfiguredPath.Resolve` + readers (`VectorStoreConfig` load/save, `UiStateConfig`, `RecentFilesConfig`) | ok |
| §2 `OaiUI/App.config` → `%APPDATA%\VecTool\vectorStoreFolders.json` | ok |
| §2 Studio `App.config`, deleted `SimpleCommand`, `NoopRecentFilesManager` | ok |
| §3.2 Seams with spec signatures | ok, plus one extra seam (deviation D1) |
| §3.3 Decorator posts once, sink plain C#, no DI cycle | ok |
| §3.4 Real recent files manager in Studio | ok (manual check: file listed) |
| §3.5 Profile load/select/create/add-folder rules | ok, plus one extra guard (D3) |
| §3.5 Convert to MD: guard, suggested path, picker, exporter, messages, `IsBusy` in `finally`, LogCtx scope | ok |
| §4 `SaveAll` failure reported (`SaveAllOrThrow`) | ok |
| §5 Tests per rule (Profile.* 14, Actions.ConvertToMd 5 + title, Shell.ProgressAndStatus 4, Config.ResolvePath) | ok |
| §5 Existing tests at baseline | ok (Q2: baseline description is wrong, the count is right) |
| T19 Docs (`CLAUDE.md`, `ARCHITECTURE.md`, changelog) | ok (`Configuration/ChangeLog.md`; there is no root `ChangeLog.md`) |

### Deviations from the spec

- **D1 `IOutputPathSuggester` seam (new).** Not in §3.2. Added during the manual check because the suggested path needs Git (current branch) and the Generated folder, which the VM must not call directly. Justified; the spec should list it (S2 reuses it for every save action).
- **D2 Out-of-scope library fixes.** `Utils/MimeTypeProvider.cs` (config path) and `Handlers/Traversal/FileValidator.cs` (logs instead of a silent `catch`), plus a test `MimeTypeProviderWorkingDirTests`. They fix a pre-existing bug that also hit WinForms; justified by the manual check, recorded there.
- **D3 Add folder with no profile selected** shows a warning "Please select or create a vector store first.". Not in the spec, sensible, but untested (Q5).
- **D4 `ShellUiSink.WorkFinish`** also sets `StatusText = "Finished"`. Not in the spec, harmless.
- **D5 Studio `NLog.config`** gained a file target (`Logs/studio-<date>.log`); needed to read the manual-check evidence.

## 3. Findings

| ID | Severity | Finding | Proposal |
|---|---|---|---|
| Q1 | **High** (before push) | Commit `23d4e92` contains `%AppData%/VecTool/Generated/recentFiles.json`: a literal `%AppData%` folder in the repo root, made by the old non-expanded path. It holds local paths (user profile, temp folders) and would go to GitHub on push. The spec (§4) said the stray folders are left for the user to delete, not committed. It also contains `.doc/26-12-15 LLM handoff export/dry-solid.md`, another feature's file that was untracked before. | Remove the `%AppData%` file from the commit (`git rm --cached`), add `/%AppData%/` to `.gitignore`. Decide whether `dry-solid.md` stays (harmless docs) or goes into its own commit. |
| Q2 | Low (docs) | CLAUDE.md says the 5 known failures are all in `MarkdownExportHandlerMockTests` and the pass count is 486. Measured: 3 there + 2 in `ConvertSelectedFoldersToMDTests` (also red on `master`), 494 pass. A future regression check against the wrong list could raise a false alarm or miss a real one. | Update the "Known red tests" line in CLAUDE.md. |
| Q3 | Low | `AvaloniaUserInterface.TotalWork` reads and writes the sink directly from the handler's thread, while `WorkStart` sets it later on the UI thread (posted). A handler that reads `TotalWork` right after `WorkStart` would get the old value. No handler reads it today (`grep TotalWork Handlers` finds only the interface). | Accept for S1; note for S2, whose handlers may use it. |
| Q4 | Low | `OutputPathSuggester.GetCurrentBranchNameAsync` swallows every exception without logging and falls back to `"unknown"`. A broken Git setup is invisible in the log. The class has no tests (Studio has no test project, by design). | Log the exception at Debug/Warning level. |
| Q5 | Low | Missing tests: add folder with no profile selected (D3); window title with no profile selected. | Two small tests in `VecTool.Studio.Tests`. |
| Q6 | Nit | `IsBusy` is written by both the VM (`true` before export, `false` in `finally`) and the sink (posted `WorkStart`/`WorkFinish`). A posted `WorkFinish` may arrive after the VM's `finally`; both write `false`, so the end state is right. | None; keep in mind when S2 adds actions whose handlers never call `WorkStart`. |

No memory leaks found: the VM event subscriptions (`ShellState`, `FolderProfileViewModel`) are on objects with the same singleton lifetime. No `async void` outside views.

## 4. Recommended follow-ups

1. Q1 before the push (amend or a new commit, user decides).
2. Q2 in CLAUDE.md.
3. Q4 and Q5 as small Phase 3 tasks in this branch, or carry them into S2's todo.
4. D1 into `spec.md` §3.2 (one line), so S2 starts from the right seam list.
5. Backlog (already recorded by the manual check): `fileSizeBytes` 0 in `recentFiles.json`; "No ignore patterns found" logged as ERROR for folders without `.gitignore`.

## 5. As-built diagrams

Layers as built. Differences from spec §6: `IOutputPathSuggester` seam with `OutputPathSuggester` in Studio (D1); `MimeTypeProvider` fix in Utils (D2).

```plantuml
@startuml
package "VecTool.Studio (Avalonia, net10.0-windows)" {
  [MainWindow.axaml] as View
  [AvaloniaDialogService] as Dlg
  [AvaloniaUserInterface\n(decorator)] as AUI
  [HandlerFactory\nMarkdownExporter, ProfileStore,\nAvaloniaAppShell] as HF
  [OutputPathSuggester\n(new, D1)] as OPS #LightYellow
}
package "VecTool.Studio.ViewModels (net10.0)" {
  [MainWindowViewModel] as MVM
  [FolderProfileViewModel] as FVM
  [ShellState] as State
  [ShellUiSink] as Sink
  [Seams: IDialogService, IHandlerFactory,\nIMarkdownExporter, IProfileStore, IAppShell,\nIOutputPathSuggester (D1)] as Seams
}
package "Libraries (net10.0)" {
  [Handlers] as H
  [Core\n(GitRunner, RecentFilesConfig)] as C
  [Configuration\n(LastSelection, PerVectorStoreSettings,\nConfiguredPath, SaveAllOrThrow)] as Cfg
  [RecentFiles] as RF
  [Utils\n(MimeTypeProvider fix, D2)] as U #LightYellow
}
[VecTool.Studio.Tests] as T

View --> MVM : compiled bindings
MVM --> FVM
MVM --> State
MVM --> Seams
FVM --> Seams
Dlg ..|> Seams
HF ..|> Seams
OPS ..|> Seams
OPS --> C : branch, Generated folder
HF --> H
HF --> AUI : IUserInterface
AUI --> Sink : Post, then forward
Sink --> State : status, progress
H --> C
H --> RF
H --> U
C --> Cfg
T --> MVM
T --> FVM
T --> Sink
@enduml
```

Convert to MD as built. Difference from spec §6: the suggested path comes from `IOutputPathSuggester`; the VM sets `IsBusy` itself before the export.

```plantuml
@startuml
actor User
participant "MainWindowViewModel" as VM
participant "IOutputPathSuggester" as P
participant "IDialogService" as D
participant "IHandlerFactory" as F
participant "MarkdownExporter\n(wraps MDHandler)" as H
participant "AvaloniaUserInterface" as AUI
participant "ShellUiSink" as S

User -> VM : Actions > Convert to MD
alt no folders
  VM -> D : ShowMessageAsync(warning)
else folders selected
  VM -> P : SuggestAsync(profile, config, Codebase_Md)
  P --> VM : Generated\\{profile}_{branch}...md
  VM -> D : PickSaveFileAsync(suggested, .md)
  alt cancelled
    D --> VM : null
  else path chosen
    VM -> VM : IsBusy = true
    VM -> F : CreateMarkdownExporter()
    VM -> H : ExportAsync(path, config)
    H -> AUI : WorkStart / UpdateProgress / WorkFinish
    AUI -> S : Post to UI thread, forward
    H --> VM : done (recent files updated)
    VM -> D : ShowMessageAsync(info, path)
  end
  VM -> VM : finally IsBusy = false
end
@enduml
```
