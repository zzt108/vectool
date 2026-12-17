# Todo — Recent Files: size and multi-row remove

Branch: `bug/recent-files-size-and-remove`. Spec: `spec.md`. Example Mapping: not used.

- [ ] **T1. Register the final file size.** In `Handlers/MDHandler.cs` replace the `using var streamWriter` declaration with a `using (...) { }` block around steps 2-5, so the writer is closed before step 6.
  - Verification: `ExportSelectedFoldersToMarkdown_ShouldRegisterTheFinalFileSize` (already added, red) is green; `dotnet test UnitTests/UnitTests.csproj` has no failures.
- [ ] **T2. Test multi-row remove (red).** Add `Commands_Remove_MultipleSelected_RemovesAll` to `VecTool.Studio.Tests/RecentFilesViewModelTests.cs`: 3 rows, 2 selected, expect 2 `RemoveFile` calls, 1 row left and one refresh.
  - Verification: the new test fails on the current code.
- [ ] **T3. Remove every selected row.** In `RecentFilesViewModel.RemoveAsync` take the paths from `SelectedRows`, or from `SelectedItem` when it is empty, before removing; call `RemoveFile` per path, then `RequestRefresh()` once, also after a mid-loop failure; log and show the error as today. Open, Show in Explorer and Copy path stay single-row.
  - Verification: T2 test and `Commands_Remove_RemovedAndRefreshed` are green; `dotnet test VecTool.Studio.Tests` has no failures.
- [ ] **T4. Update the backlog.** Remove the two fixed entries from `.doc/plans-issues.md`.
  - Verification: `git diff .doc/plans-issues.md` shows only those two entries removed.
- [ ] **T5. Full build and test.**
  - Verification: `dotnet build VecTool.sln` succeeds and `dotnet test VecTool.sln` has no failures.
- [ ] **T6. Guided manual check** (manual, with the user).
  - Verification: after an MD export the Recent Files entry shows a non-zero size equal to the file's size in Explorer; two selected rows both disappear on "Remove"; outcome recorded in `manual-check.md`.
