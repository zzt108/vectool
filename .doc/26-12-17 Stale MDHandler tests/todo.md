# Todo — Stale MDHandler tests

Branch: `bug/stale-mdhandler-tests` (from `master`, independent of PR #7 `chore/remove-oaiui`). Example Mapping: none. Test stack: NUnit 4 + Shouldly.

- [x] 1. Baseline: run `dotnet test UnitTests/UnitTests.csproj` on the branch and record pass / skip / fail counts here.
  - **Verification:** exactly the 5 known failures (`MultipleFolders`, `WithSubfolders`, `InvalidInput` x2, `UpdatesUiProgress`); counts noted below this task.
  - **Done:** 521 pass, 3 skipped, 5 fail (the 5 known ones). Higher pass count than `spec.md` §5 expects, because this branch still has the OaiUI tests.
- [x] 2. Rewrite `ExportSelectedFoldersToMarkdown_MultipleFolders_ShouldIncludeAllInMarkdown` (`UnitTests/Handlers/ConvertSelectedFoldersToMDTests.cs`): load output with `XDocument.Load`; assert `codebase/@totalFiles` = 2; one `file` element whose `path` ends with each file name; each `content` contains that file's text; no order dependency.
  - **Verification:** `dotnet test UnitTests/UnitTests.csproj --filter "FullyQualifiedName~ConvertSelectedFoldersToMDTests.ExportSelectedFoldersToMarkdown_MultipleFolders"` passes (count > 0).
- [x] 3. Rewrite `ExportSelectedFoldersToMarkdown_WithSubfolders_ShouldIncludeAllFiles` (same file): XML parse; `totalFiles` = 2; `file` element for the main file and one for the sub file whose `path` contains the subfolder name; both contents present. Extract a small shared XML-reading helper in the test class only if both tests repeat the same lines.
  - **Verification:** filter `FullyQualifiedName~ConvertSelectedFoldersToMDTests` passes, all tests in the class green.
- [x] 4. Fix `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` (`UnitTests/Handlers/MarkdownExportHandlerMockTests.cs`): the `null` and `[]` `TestCase` rows expect "Folder list cannot be null or empty" (case-insensitive contains); output-path rows unchanged.
  - **Verification:** filter `FullyQualifiedName~MarkdownExportHandlerMockTests.ExportSelectedFolders_InvalidInput` passes, all rows green.
- [x] 5. Fix `ExportSelectedFolders_UpdatesUiProgress` (same file): assert `WorkStart` received once and `WorkFinish` received once; drop the `UpdateStatus` assertion.
  - **Verification:** filter `FullyQualifiedName~MarkdownExportHandlerMockTests` passes, all tests in the class green.
- [x] 6. Full run: `dotnet build VecTool.sln`, `dotnet test UnitTests/UnitTests.csproj`, `dotnet test VecTool.Studio.Tests`.
  - **Verification:** `UnitTests` 0 failures (baseline pass + 5, same skipped; rerun once if only `ShouldPerformWellOnLargeProjects` fails on a cold build); `VecTool.Studio.Tests` 0 failures. Counts recorded here.
  - **Done:** build 0 errors; `UnitTests` 526 pass, 3 skipped, 0 fail; `VecTool.Studio.Tests` 190 pass.
- [x] 7. Update project `CLAUDE.md` "Known red tests" line: no known red tests in `UnitTests`, with the counts from task 6 and the date.
  - **Verification:** line states 0 failures and the measured counts; the mirror hook copies it (no commit in AiPrompts unless asked).

Manual check: none (test-only change, see `spec.md` §5).
