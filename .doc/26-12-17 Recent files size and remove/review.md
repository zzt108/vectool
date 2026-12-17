# Review — Recent Files: size and multi-row remove

Phase 4, 2026-12-17. Branch `bug/recent-files-size-and-remove`, diff = working tree against `HEAD` (nothing committed yet).

## Summary & verdict

**Ready.** Both fixes match the spec. Build: 0 errors. Tests: `UnitTests` 506 pass / 3 skipped / 0 fail (+1), `VecTool.Studio.Tests` 193 pass (+1), `Export.Docx.Tests` 3, `Export.Pdf.Tests` 3. No red tests. Two low findings, no blocker.

Guided manual check: **ran and passed** (see `manual-check.md`): stored size 30164 equals the file on disk; four rows removed at once, then one refresh; the single-row fallback works. Not checked: the Size column text in the UI (only the stored value).

## Spec compliance

- [x] `MDHandler`: `using (...) { }` around steps 3-5, writer closed before step 6 reads `FileInfo.Length`.
- [x] `RemoveAsync`: paths from `SelectedRows`, fallback `SelectedItem`, taken before removing; `RemoveFile` per path; one `RequestRefresh()`.
- [x] Nothing selected: no-op.
- [x] Failure mid-loop: earlier rows stay removed, error logged and shown, list refreshed.
- [x] Open / Show in Explorer / Copy path stay single-row (`RunOnSelectedAsync` untouched).
- [x] No interface change.
- [x] Tests from §5: `ExportSelectedFoldersToMarkdown_ShouldRegisterTheFinalFileSize`, `Commands_Remove_MultipleSelected_RemovesAll`; fallback covered by `Commands_Remove_RemovedAndRefreshed`.
- [~] §2 says `.doc/plans-issues.md`: "remove the two entries". The diff removes them but also **adds three unrelated entries** (see F1).

## Findings

| # | Severity | Finding | Proposal |
|---|---|---|---|
| F1 | Low | `plans-issues.md` diff carries three new backlog lines (app icon, drag to VS Code, main form edit/remove) next to the two removals. They are legitimate backlog items, but not part of this fix. | Accept; mention them in the commit message, or commit the backlog on its own. |
| F2 | Low (fixed: T7) | No test for the mid-loop failure path (spec §4): first `RemoveFile` ok, second throws -> error dialog and refresh still happen. The path is new code. | Add one test (`Commands_Remove_FailsMidLoop_RefreshesAndShowsError`) if you want it covered; otherwise accept. |
| F3 | Info | The size fix is only in `MDHandler`. The other four handlers register after the file is closed (checked by grep and read in the earlier backlog analysis), so no change needed. | None. |
| F4 | Info | Entries already stored with size 0 stay 0 until re-exported (spec §4, accepted). | None. |

No memory leaks, no new threading: `RemoveFile` still runs on the calling thread, as before. 200 saves worst case is accepted in the spec.

## As-built vs spec diagrams

No deviation: the flow is the one in `spec.md` §6 (targets, `RemoveFile` per target, one refresh), and the writer is disposed before the size is read.

```plantuml
@startuml
start
:Remove command;
:paths = SelectedRows (or SelectedItem);
if (paths empty?) then (yes)
  stop
endif
:RemoveFile for each path;
if (exception?) then (yes)
  :log error;
  :RequestRefresh;
  :show error dialog;
else (no)
  :RequestRefresh once;
endif
stop
@enduml
```

```plantuml
@startuml
MDHandler -> StreamWriter : write XML (using block)
MDHandler -> StreamWriter : Dispose (flush, close)
MDHandler -> FileInfo : Length
MDHandler -> RecentFilesManager : RegisterGeneratedFile
@enduml
```

## Recommended follow-ups

- F2: done (T7).
- Backlog: nothing new from this review.
