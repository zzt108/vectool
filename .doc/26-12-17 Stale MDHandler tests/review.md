# Review — Stale MDHandler tests (Phase 4)

Date: 2026-12-17. Branch: `bug/stale-mdhandler-tests`, draft PR #8. Reviewed: the working tree against merge base `d29dfda`.

## Summary & verdict

**Accepted, ready to commit.** The 5 stale tests now match the behavior of `MDHandler`. No production code changed.

- `dotnet build VecTool.sln`: 0 errors, 21 warnings.
- `UnitTests`: 526 pass, 3 skipped, 0 fail.
- `VecTool.Studio.Tests`: 190 pass, 0 fail.

Guided manual check: not run. `spec.md` §5 declares none (test-only change).

## Spec compliance

- [x] Format tests load the output with `XDocument.Load`, check `totalFiles`, `path` and `content`, with no order dependency.
- [x] Subfolder test checks that the sub file's `path` contains the subfolder name.
- [x] `InvalidInput` rows for `null` and `[]` expect "Folder list cannot be null or empty".
- [x] Progress test checks `WorkStart` and `WorkFinish` once each, no `UpdateStatus`.
- [x] Project `CLAUDE.md` "Known red tests" line updated with the measured counts.
- [x] No change in `Handlers/MDHandler.cs` or `XmlMarkdownWriter.cs`.
- [x] Test counts: 526 pass instead of the 505 in §5, because this branch still has the OaiUI tests (noted in `todo.md`).

## Findings

| ID | Severity | Finding |
|---|---|---|
| F1 | Low (pre-existing) | The `null` and `[]` rows of `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` run the same input: the test maps `null` to an empty list, so the `FolderPaths == null` branch of the guard in `MDHandler` is never exercised. |
| F2 | Info | The code changes and the `todo.md` ticks are not committed yet; PR #8 holds only the plan commit. |
| F3 | Info | Local `master` is 2 backlog commits ahead of `gitHUB/master` (`1e02bc7`, `24670ca`). They are not part of this branch. |
| F4 | Info | `CLAUDE.md` quotes counts for both this branch and `chore/remove-oaiui` (PR #7). They go out of date once both PRs are merged. |

## Recommended follow-ups

1. Commit and push the change to PR #8.
2. F1, optional: drop the duplicate row, or set `FolderPaths = null!` for it if the setter keeps the null.
3. F4: re-measure and update the line after both PRs are merged.

The related production bug (`fileSizeBytes: 0` in the Recent Files entry after an MD export) is already in `.doc/plans-issues.md` and out of scope here.

## As-built design

No deviation from the diagram in `spec.md` §6.

```plantuml
@startuml
title MDHandler export as checked by the fixed tests (as built)
actor Test
participant MDHandler
participant "IUserInterface\n(mock)" as UI
participant XmlMarkdownWriter as W
database "output file" as F

Test -> MDHandler : ExportSelectedFolders(outputPath, config)
alt invalid input
  MDHandler --> Test : ArgumentException
else valid
  MDHandler -> UI : WorkStart
  MDHandler -> MDHandler : enumerate files + collect metadata
  MDHandler -> W : header, files, footer
  W -> F : <codebase><file path><content>
  MDHandler -> UI : WorkFinish
  Test -> F : XDocument.Load (format tests)
  Test -> UI : Received(1) WorkStart / WorkFinish (progress test)
end
@enduml
```
