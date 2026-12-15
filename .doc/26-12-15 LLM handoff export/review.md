# Review — LLM handoff export (Phase 4)

Date: 2026-12-15 · Branch `feature/llm-handoff-export` vs `master` (uncommitted working tree) · Spec: `spec.md`.

## 1. Summary & verdict

**Verdict: ready, with 1 medium and 4 low findings. No blocker.**

- Build: 0 errors.
- Tests: 477 passed, 13 failed, 3 skipped. The 13 failures are exactly the known red list in `CLAUDE.md` (`MarkdownExportHandlerTests`, `ConvertSelectedFoldersToMDTests`, `PromptMetadataTests.Parse_*`, `Handler_NeverCallsIsFileExcludedDirectly`). No new failures.
- Guided manual check: **ran** (2026-12-15, see `manual-check.md`). Lean, overview and handoff output verified on the real Repomix 1.8.0; it found the token-count bug (no-break space separator, 48 084 read as 48), which was fixed and re-checked in the app. Optional other-LLM questions were not run.

## 2. Spec compliance

| Spec item | Status |
|---|---|
| Lean export (`--compress --remove-comments --remove-empty-lines`) | OK (`RepomixOptions.Lean`, menu item, `_lean`) |
| Handoff pack: instruction file (handoff text + user + project `CLAUDE.md`, no `@` lines), feature folder, changed files in full, `--include-diffs`, only `--remove-empty-lines`, config JSON | OK |
| Project overview: whole repo, Lean, overview text + project `CLAUDE.md` only | OK |
| Token count in all three success messages, "token count unknown" fallback | OK |
| Base branch `master` else `main`; on base branch the message says so | OK |
| Temp files deleted in `finally`, also on failure/throw | OK (tested) |
| Not a git repo: error, no Repomix call | OK (tested) |
| Never `--no-security-check` | OK (tested) |
| Brace-in-name warning | OK (tested) |
| `GitRunner : IGitRunner`, per-call `new GitRunner(dir)`, `-c core.quotepath=false` | OK |
| "Check the pack for secrets" notice | OK (dialog footer + USER_GUIDE) |

## 3. Findings

**F1 (medium) Empty include list packs the whole repo.** `HandoffPackBuilder.BuildAsync` (`Handlers/HandoffPackBuilder.cs`): with no feature folder *and* no changed files (clean tree on the base branch), `include` is `[]`. Repomix treats an empty include as "everything", so the "handoff" becomes an uncompressed full-repo pack (huge, and it ignores the "only what the LLM needs" intent). Spec §4 says "no changed files: only instructions + feature docs; allowed", which assumes at least the feature folder. Proposal: when `include` is empty, show a warning and return null (nothing to hand off), plus one test.

**F2 (low) Packs saved inside the repo get packed into later packs.** Already in `manual-check.md`: a 1.2 MB `overview.xml` untracked in `Handlers/` inflated later packs 5-10x. Same for the stray untracked `%AppData%/VecTool/Generated/recentFiles.json` inside the repo root (literal folder `%AppData%`, not ignored; cause not found in code, likely a path with an unexpanded env var from a run). Proposal: exclude `*.xml` outputs or the recent-files output folder from the changed-file list; or warn when the output path is inside the repo. Needs a decision (spec says "no extra exclusions").

**F3 (low) Cancellation tokens ignored in new `GitRunner` methods** (`Core/GitRunner/GitRunner.Commands.cs`): `GetRepoRootAsync`, `BranchExistsAsync`, `GetChangedFilesAsync` accept a token but never pass it on (`RunGitCommandAsync` has no token parameter). UI passes none today; harmless now.

**F4 (low) `BranchExistsAsync` swallows every exception** and returns false; a git timeout on `master` would silently fall to `main`/`HEAD`. The HEAD fallback shows a warning, so the user is told. Accept.

**F5 (low) Docs drift.**
- `todo.md` task 10 still says "escaped feature glob"; spec §4 dropped escaping (measured). Fix the wording.
- `spec.md` §4 describes token parsing as "strip `,` and `.`"; as built it also joins digit groups across spaces and mojibake separators (`ParseTotalTokens`).
- `spec.md` §2 lacks `Handlers/HandoffResources.cs`, `UnitTests/Handlers/HandoffResourcesTests.cs`, `OaiUI/MainForm/MainForm.Core.cs` (event wiring).

## 4. Deviations from the spec design

- `BuildAsync(featureFolder)` is `string?` (spec: `string`): needed for the "no feature folder" warning path. Better than spec.
- Changed-file filtering uses `File.Exists` instead of dropping "directory entries": also drops files deleted in the working tree after being added on the branch. Superset of the spec.
- UI helpers extracted (`EnsureFoldersSelected`, `AskRepomixOutputPathAsync`, `ShowRepomixSuccess`, `ExportSelectedFolderWithRepomixAsync`): removes duplication across the 3+1 actions. Not in spec, fine.
- `HandoffResources` is a separate internal class, not part of the builder.

## 5. As-built diagram

```plantuml
@startuml
title As-built — three actions
actor User
participant MainForm
participant HandoffPackBuilder as HPB
participant GitRunner as Git
participant RepomixHandler as RH

User -> MainForm : Lean / Handoff / Overview
MainForm -> MainForm : EnsureFoldersSelected\nAskRepomixOutputPathAsync
alt Lean
  MainForm -> RH : RunRepomixAsync(folder, out, Lean)
else Handoff / Overview
  MainForm -> HPB : ResolveRepoRootAsync
  HPB -> Git : GetRepoRootAsync
  opt Handoff
    MainForm -> User : FolderBrowserDialog (FindActiveFeatureFolder)
    MainForm -> HPB : BuildAsync
    HPB -> Git : BranchExistsAsync, GetChangedFilesAsync
    note right: F1: empty include -> whole repo
  else Overview
    MainForm -> HPB : BuildOverviewAsync
  end
  HPB -> HPB : temp instruction (+config) file
  HPB -> RH : RunRepomixAsync(root, out, options)
  HPB -> HPB : delete temp files (finally)
end
RH --> MainForm : RepomixResult(path, tokens)
MainForm -> User : "Saved ... (~N tokens)"
@enduml
```

Same shape as the spec diagram; the only structural difference is the shared UI helpers and the Lean path going straight to `RepomixHandler`.

## 6. Recommended follow-ups

1. F1: guard the empty include list (code + test). Recommended.
2. F2: decide whether to exclude `*.xml`/the output folder or just warn.
3. F5: fix the doc drift (`todo.md` task 10, `spec.md` §2 and §4).
4. F3/F4: accept.
