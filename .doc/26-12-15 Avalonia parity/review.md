# QA Review — Avalonia parity, slice S1 (Phase 4, second pass)

Scope: `git diff master` of branch `feature/avalonia-parity-s1` (2 commits, `2ea492c` at HEAD, not pushed) **plus the uncommitted working tree** (20 modified + 4 new files: the Phase 5/6 follow-ups T22–T31). Reviewed 2026-12-15. The first pass (before the follow-ups) found Q1–Q6; their status is in section 3.

## 1. Summary & verdict

**Verdict: ready for push, after the follow-up work is committed and one manual re-check.** The code matches the spec, build is green (0 errors), all new tests pass, and the failing set is exactly the 5 known pre-existing failures. The only open points are process ones: the follow-ups are not committed yet (R1), and two UI changes made after the manual check (suggested save path via `OutputNaming`, Remove button) have not been looked at by a human (R2).

Build + tests (`dotnet build` / `dotnet test VecTool.sln`, 2026-12-15):

| Assembly | Result |
|---|---|
| `VecTool.Studio.Tests` | 36 pass (was 24 in the first pass) |
| `UnitTests` | 512 pass, 5 fail, 3 skipped (baseline 486 pass: +26 new tests, 0 new failures) |
| `Export.Docx.Tests` / `Export.Pdf.Tests` | 3 + 3 pass |

The 5 failures are the known set: 3 in `MarkdownExportHandlerMockTests` (`ExportSelectedFolders_InvalidInput_*` ×2, `ExportSelectedFolders_UpdatesUiProgress`) and 2 in `ConvertSelectedFoldersToMDTests` (`*_MultipleFolders_*`, `*_WithSubfolders_*`, also red on `master`). CLAUDE.md now says so (Q2 closed).

**Guided manual check:** ran with the user on 2026-12-15 (`manual-check.md`), passed; it found two bugs, both fixed (save dialog folder, `MimeTypeProvider` working directory). It predates T23 (naming moved to `OutputNaming`) and T31 (Remove profile), so it does not cover them (R2). Cleanup of the `vt-manual-check` profile and the `user-settings.json` restore is still the user's.

## 2. Spec compliance checklist

| Spec item | Status |
|---|---|
| §2 New `VecTool.Studio.ViewModels` (net10.0, CommunityToolkit.Mvvm, no Avalonia) | ok |
| §2 New `VecTool.Studio.Tests`, references only ViewModels | ok |
| §2 Moved `LastSelectionService`, `PerVectorStoreSettings`; callers updated | ok |
| §2 `ConfiguredPath.Resolve` + readers (`VectorStoreConfig`, `UiStateConfig`, `RecentFilesConfig`) | ok; path default now in one `ResolveConfigPath` (D2) |
| §2 `OaiUI/App.config` → `%APPDATA%\VecTool\vectorStoreFolders.json` | ok |
| §2 Studio `App.config`, deleted `SimpleCommand`, `NoopRecentFilesManager` | ok |
| §3.2 Seams with spec signatures | ok, plus `IOutputPathSuggester` (D1, now in spec §3.2) and `ConfirmAsync` (D6) |
| §3.3 Decorator posts once, sink plain C#, no DI cycle | ok |
| §3.4 Real recent files manager in Studio | ok |
| §3.5 Profile load/select/create/add-folder rules | ok, plus extra guard (D3, now tested) |
| §3.5 Convert to MD: guard, suggested path, picker, exporter, messages, `IsBusy` in `finally`, LogCtx scope | ok; `IsBusy` now tested |
| §4 `SaveAll` failure reported (`SaveAllOrThrow`) | ok; exception type pinned (`UnauthorizedAccessException`) |
| §5 Tests per rule | ok |
| §5 Existing tests at baseline | ok |
| T19 Docs (`CLAUDE.md`, `ARCHITECTURE.md`, `Configuration/ChangeLog.md`) | ok, except R4 |

### Deviations from the spec

- **D1 `IOutputPathSuggester` seam.** Added during the manual check; recorded in the spec. Its naming and branch lookup now live in `Core/Helpers/OutputNaming.cs` (12 tests); `OutputPathSuggester` in Studio is wiring only.
- **D2 Out-of-scope library fixes.** `Utils/MimeTypeProvider.cs` (relative config read) and `FileValidator` logging; `MimeTypeProvider` loader made `internal` with `InternalsVisibleTo UnitTests` (Utils, Core) so the test is order-independent. Justified, recorded.
- **D3** Add folder with no profile: warning + test. **D4** `WorkFinish` sets `StatusText = "Finished"`: tested. **D5** Studio `NLog.config` file target.
- **D6 Remove profile (T31, user request after the manual check).** Not in the spec: `RemoveProfileCommand` (Yes/No confirm, save with rollback, selects the neighbour), `IDialogService.ConfirmAsync`, `MessageDialog` Yes/No mode, "Remove" button. It removes only the profile entry, never the folders. 5 tests. Closing the dialog with the window's X counts as No (`Confirmed` stays false): correct.

## 3. Findings

First-pass findings:

| ID | Status | Note |
|---|---|---|
| Q1 stray `%AppData%` file in the commit | **closed** | not tracked any more (`git ls-files` empty), `/%AppData%/` is in `.gitignore`; the other feature's `dry-solid.md` is no longer in the tree |
| Q2 CLAUDE.md "Known red tests" | **closed** | line matches the measured set |
| Q3 `TotalWork` written from the handler thread | open, accepted | no handler reads it; revisit in S2 |
| Q4 branch lookup swallows the exception | **closed** | `OutputNaming.GetCurrentBranchNameAsync` logs a Warning, test with a throwing lookup |
| Q5 missing no-profile tests | **closed** | `AddFolder_NoProfileSelected_*`, `WindowTitle_NoProfile_*` |
| Q6 `IsBusy` written by VM and sink | open, nit | end state is right; relevant when S2 actions skip `WorkStart` |

New findings:

| ID | Severity | Finding | Proposal |
|---|---|---|---|
| R1 | **Medium** (process) | T22–T31 (20 modified + 4 new files, +354/−77 lines, plus `todo.md`, `test-quality.md`, `dry-solid.md`) are only in the working tree. A push now would not contain them; a lost working tree would lose them. | Commit them (one commit, message shown for approval first) before the push. |
| R2 | Low | **Closed: re-check passed 2026-12-15 (`manual-check.md`).** Was: not seen by a human yet: the Studio save dialog suggestion after the `OutputNaming` move (T23 verification), and the Remove button + confirm dialog (T31 verification). Unit tests cover the logic, not the dialog wiring (`MessageDialog.Confirmed`, button visibility, `CanExecute` refresh in the `ComboBox`). | Short re-run of the manual check: Convert to MD (suggested name `<profile>_<branch>_...md` under Generated), create a throwaway profile, Remove → No, Remove → Yes. Add the steps to `manual-check.md`. |
| R3 | Low | Removing a profile leaves its entry in the stored last selection (`user-settings.json`). Load handles a missing profile (rule `Profile.LoadRestoresLast`), so it is harmless, just stale data. | Accept. |
| R4 | Nit (docs) | `Configuration/ChangeLog.md` mentions S1 but not the Remove button. | One clause in the S1 entry. |
| R5 | Nit | `Utils/Utils.csproj` lost its UTF-8 BOM in the diff (editor noise). | Restore the BOM or ignore. |

No memory leaks found: VM event subscriptions are between objects with the same singleton lifetime; `MessageDialog` instances are short-lived and not subscribed to anything long-lived. No `async void` outside views.

## 4. Recommended follow-ups

1. R1: commit the follow-ups (approval of the message first), then push and open the draft PR per Phase 2 slot if not yet open.
2. R2: short manual re-check with the user (I prepare the steps).
3. R4, R5: trivial, with the commit.
4. Backlog (recorded): WinForms still has its own copies of `SanitizeFileName` and the branch lookup (switch to `OutputNaming` later); `fileSizeBytes` is 0 in `recentFiles.json`; "No ignore patterns found" logged as ERROR for folders without `.gitignore`.

## 5. As-built diagrams

Layers as built. Differences from spec §6: `IOutputPathSuggester` seam, wiring in Studio, naming in Core `OutputNaming` (D1); Remove profile + `ConfirmAsync` (D6); `MimeTypeProvider` fix in Utils (D2).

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
  [Core\n(GitRunner, RecentFilesConfig,\nOutputNaming)] as C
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
OPS --> C : OutputNaming (branch, name), Generated folder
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
