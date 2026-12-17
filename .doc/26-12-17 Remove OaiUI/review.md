# Phase 4 QA Review — Remove OaiUI (WinForms)

Branch: `chore/remove-oaiui` · Base: `master` · Reviewed: 2026-12-17 (staged diff, not yet committed)

## 1. Summary & verdict

The deprecated WinForms project `OaiUI` (`Vectool.UI.csproj`) is removed from the repo and the solution, together with
its 8 test files in `UnitTests` (WinForms panels, ProgressManager, versioning tests bound to the `VecTool.UI` assembly).
Docs, VS Code launch/tasks and `publish.cmd` now point at `VecTool.Studio`.
59 files, +22 / −6675.

**Verdict: ready to commit**, with three low-severity doc follow-ups (F1–F3) that are cheap to do in this branch.

There is no `spec.md` for this chore: the reference is the decision recorded in the project `CLAUDE.md`
("`OaiUI` is deprecated and was removed … on 2026-12-17").

## 2. Checks run

| Check | Result |
|---|---|
| `dotnet build VecTool.sln` | Compiles; the copy step of `VecTool.Studio` fails only because a running `VecTool.Studio` (PID 73756) locks its `bin` DLLs (MSB3027). |
| `dotnet build VecTool.Studio -o <scratch>` | Build succeeded, 0 errors (proves the lock is the only build problem). |
| `dotnet test VecTool.sln --no-build` | `UnitTests` 500 pass / 3 skipped / 5 fail; `VecTool.Studio.Tests` 190 pass; Docx 3, Pdf 3 pass. |
| Known red tests | The 5 failures are exactly the 5 known ones (`MarkdownExportHandlerMockTests` x3, `ConvertSelectedFoldersToMDTests` x2). No new failures. |
| Leftover references (`git grep oaiui\|Vectool.UI\|WinForms`) | No project/code reference left; only comments and docs (see findings). |
| Manual check | Not run and not needed: no production behaviour changed. `publish.cmd` was not executed. |

## 3. Compliance checklist (against the CLAUDE.md decision)

- [x] `OaiUI/` removed from repo (47 files) and `VecTool.sln` (project entry, build configs, `vectorStoreFolders.json` solution item).
- [x] `UnitTests.csproj` no longer references `Vectool.UI.csproj`; WinForms-only tests deleted.
- [x] No remaining test depends on the deleted assembly (deleted versioning tests loaded `VecTool.UI` by name).
- [x] `publish.cmd`, `.vscode/launch.json`, `.vscode/tasks.json` target `VecTool.Studio` (`net10.0-windows`).
- [x] `README.md`, `.doc/ARCHITECTURE.md` describe Avalonia as the only UI.
- [x] `PerVectorStoreSettings.cs` header comment fixed (only non-doc source change).
- [x] `.doc/USER_GUIDE.md` and CHANGELOG updated after the review (F1, F2); `.doc/TESTING.md` STA note goes with F4.

## 4. Findings

| ID | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| F1 | Low | `.doc/USER_GUIDE.md:84` | Still says Studio "does not have all the features of the WinForms app yet". Misleading now that it is the only UI. | Reword to describe Studio as the UI and list what is still missing (settings, prompts). |
| F2 | Low | `.doc/CHANGELOG.md` | No entry for the removal of the WinForms UI. | Add an "Removed" entry dated 2026-12-17. |
| F3 | Low | Code comments: `VecTool.Studio.ViewModels/ShellUiSink.cs:61`, `VecTool.Studio/Services/ServiceProviderFactory.cs:109`, `VecTool.Studio/Views/FileTypeBrushConverter.cs:8`, `VecTool.Studio/Views/RecentFilesView.axaml.cs:164`, `VecTool.Studio/Services/GitChangesExporter.cs:8`, `VecTool.Studio/Services/OutputPathSuggester.cs:11`, `Core/Helpers/OutputNaming.cs:8,15`, `RecentFiles/FileRecentFilesStore.cs:41`, `VecTool.Studio.Tests/ShellUiSinkTests.cs:37` | Comments point to WinForms files/methods that no longer exist in the tree. Harmless, but a reader cannot follow them. | Either leave (they explain parity origin) or prefix with "the former WinForms UI (git history)". Recommend: leave, low value. |
| F4 | Info | `UnitTests/UnitTests.csproj` (`net10.0-windows7.0`), `UnitTests/AssemblyAttributes.cs:4-7` (STA, single worker), `.doc/TESTING.md:33` | The STA apartment and Windows TFM were justified by WinForms drag-drop tests, which are gone. May no longer be needed; dropping them could speed tests up. Not verified. | Backlog item: try `net10.0` + default apartment, keep if green. |
| F5 | Info | Deleted `UnitTests/Versioning/*` | The versioning scheme (`Directory.Build.props` FileVersion shape) now has no test at all. The deleted tests were already broken/inconclusive (hard-coded `src/VecTool.UI/.../net8.0-windows` path). | Backlog item (optional): a versioning shape test against `VecTool.Studio`'s assembly. |
| F6 | Info | `.vtignore:2-3` | Commented-out `;OaiUI/` lines are dead. | Delete the two lines. |
| F7 | Info | Disk only | Untracked `OaiUI/bin`, `OaiUI/obj`, `OaiUI/Vectool.UI.csproj.user` remain (expected per CLAUDE.md). | Delete manually when convenient (not part of the commit). |
| F8 | Info | `UnitTests/UnitTests.csproj:1` | UTF-8 BOM removed as a side effect of the edit. Harmless. | None. |

Pre-existing, not caused by this diff: `README.md` tech table says .NET "8.0+" next to `net10.0-windows`.

## 5. Recommended follow-ups

1. In this branch, before the commit: F1, F2, F6 (doc-only, a few lines).
2. Backlog (`.doc/plans-issues.md`): F4 (UnitTests TFM / STA cleanup), F5 (versioning test for Studio).
3. Stop the running `VecTool.Studio` before the next full `dotnet build VecTool.sln`.

**Outcome (2026-12-17):** F1, F2, F6 fixed in this branch (`USER_GUIDE.md`, `CHANGELOG.md` "Removed", `.vtignore`).
F4, F5 added to `.doc/plans-issues.md`. F3 left as is. Phase 5 (test review) skipped by the user.

## 6. As-built diagram

Deviation from the old `ARCHITECTURE.md` diagram: the Presentation layer has a single UI (`VecTool.Studio`) bound
to `VecTool.Studio.ViewModels`; `ProgressPanel` and `RecentFilesPanel` are gone. Matches the updated ARCHITECTURE.md.

```plantuml
@startuml
skinparam componentStyle uml2
package "Presentation" {
  [VecTool.Studio\n(Avalonia, net10.0-windows)] as UI
  [VecTool.Studio.ViewModels\n(net10.0)] as VM
}
package "Application" {
  [Handlers] as H
}
package "Domain / Infrastructure" {
  [Core] as Core
  [Configuration] as Cfg
  [RecentFiles] as RF
}
package "Tests" {
  [UnitTests] as UT
  [VecTool.Studio.Tests] as ST
}
UI ..> VM : binds
UI ..> H : HandlerFactory
VM ..> Cfg
H ..> Core
H ..> Cfg
UI ..> RF
UT ..> H
UT ..> Core
ST ..> VM
note right of UI : OaiUI (WinForms) removed;\nlives only in git history
@enduml
```

## 7. Round 2: follow-ups T0–T6 (2026-12-17, pushed at `5013e6c`)

**Verdict: ready to merge.** No production code changed; all seven tasks in `todo.md` match the diff.

| Check | Result |
|---|---|
| `dotnet build VecTool.sln` (incremental) | 0 errors, 16 warnings |
| `dotnet test VecTool.sln --no-build` | `UnitTests` 505 pass / 3 skipped; Studio 192; Docx 3; Pdf 3; 0 fail |
| Shared state vs. parallel fixtures | The `CurrentDirectory` test is `[NonParallelizable]`; `TEST_API_KEY` is used by one fixture only |
| Manual check | Not run and not needed: test-only and doc-only changes |

F4 and F5 are done. The as-built diagram in section 6 is unchanged.

| ID | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| F9 | Low | `Constants/README.md:30` | "Integration Projects" still lists `OaiUI.csproj`. Missed in round 1. | Replace with `VecTool.Studio.csproj`. |
| F10 | Info | PR #7 description | Still reports 500 pass / 5 fail and calls F4/F5 open. | Update the description before merge. |
