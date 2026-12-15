# Test review — Avalonia parity, slice S1 (Phase 5)

Scope: the tests in `git diff master...HEAD` (branch `feature/avalonia-parity-s1`, commit `2ea492c`) and the coverage of the changed production files. Reviewed 2026-12-15. Findings of `review.md` (Q1–Q6) are referenced, not repeated.

## 1. Summary & verdict

**Verdict: tests are mostly sound; one test is silently green in the full run (T1), and the exact bug class that started this slice (a path setting that is not expanded) has no test at the place where it happened (T2).** The rest is gaps in cheap-to-test ViewModel code and one logic class in an untestable assembly (T3).

- 24 new tests in `VecTool.Studio.Tests`, plus 8 in `UnitTests` (`ConfiguredPathTests` 5 cases, `VectorStoreConfigPersistenceTests` 2, `MimeTypeProviderWorkingDirTests` 1, moved-class tests with only `using` changes).
- Test stack as the project says: NUnit 4 + Shouldly + NSubstitute, one assertion style per file. No Reqnroll/feature files, no `.doc/rules-overview.md`, no `.doc/rules.md`: the spec decided against Example Mapping (§5), so checklist items 10–12 (vocabulary, silent-green cells in examples, declarative steps) and the overview check do not apply. The spec's "Rule" names appear only as test-name prefixes (`LoadRestoresLast_...`), which match the spec table one to one.
- Checklist items 2 (independent oracle), 3 (name matches assertion), 5 (shared paths: temp folders with a GUID, cleaned up), 7 (change detector) and 9 (thinking-aloud comments) are clean in all new tests. Item 6 (environment): see T1.

## 2. Findings

| ID | Severity | Item | Finding | Proposal |
|---|---|---|---|---|
| T1 | **[HIGH]** | 1 can it fail / 6 environment | `MimeTypeProviderWorkingDirTests` is **green in the full run even with the fix removed**. `MimeTypeProvider` loads its dictionaries in a static constructor, once per process; any earlier test that touches it (with the normal working directory) fills the cache, and the test then never exercises the load. Measured 2026-12-15: with `File.ReadAllText(fileName)` (the old relative read) put back, `UnitTests` still shows the same 5 known failures and 494 pass; the test alone goes red. The fix is therefore unprotected in CI. | Test the loader directly: make `LoadDictionaryFromFile` `internal` (+ `InternalsVisibleTo`, or take the base directory as a parameter) and assert it with a changed working directory and no static state. Keep the current test only if it is made order-independent. |
| T2 | **[MED]** | 1 can it fail | `ConfiguredPathTests` proves the helper, not the wiring. The stray `%AppData%` folder came from readers that used the raw setting; nothing checks that they now call the helper. `RecentFilesConfig.FromAppConfig` has an `IAppSettingsReader` seam, so a fake reader returning `%APPDATA%\x` and an assertion on `OutputPath` is a 5-line test (line 58 is only half covered). `UiStateConfig.InferConfigDirectory` (changed line 174; lines 176-189 never run) and the default-path branch of `VectorStoreConfig.LoadAll/SaveAllOrThrow` (branch lines 88, 110, 1 of 4) have no seam. | Add the `RecentFilesConfig` test now. For the other two: pass the setting in as an optional parameter (like `configPath`, already there for `LoadAll`) and test with `%APPDATA%`, or accept with the reason "covered by the guided manual check (profiles loaded from `%APPDATA%\VecTool`)". |
| T3 | **[HIGH]** | coverage rule: logic outside a testable assembly | `VecTool.Studio/Services/OutputPathSuggester.cs` has no coverage data (the Studio host has no test project). It holds real logic: `SanitizeFileName` (copy of the WinForms one), the `{profile}_{branch}` naming, the `"unknown"` fallback and joining with the Generated folder. The manual check found the save dialog opening in the wrong folder here (review D1), so it already had one defect. | Move the pure part (sanitize + naming + folder join, with the Git branch lookup behind a `Func<Task<string>>` or the existing seam) into a `net10.0` library and test it there; the WinForms `MainForm.SanitizeFileName` can then share it (candidate for Phase 6). Examples: `"my/profile"` → `my_profile`, `"a__b"` → `a_b`, `null` branch → `unknown`. |
| T4 | **[MED]** | missing examples | `ShellUiSink` lines 47-61 and 74-77 never run: (a) `ShowMessage` when the dialog service throws is swallowed and logged (an exception on a fire-and-forget task would otherwise be unobserved); (b) `WorkStart` with no folders must give `ProgressMaximum` 1 (guards a zero-width progress bar); (c) a folder that cannot be enumerated counts as 1; (d) `WorkFinish` sets `StatusText` "Finished" (deviation D4 of `review.md`, asserted nowhere). | Four small tests in `ShellUiSinkTests`: dialog throws → no exception escapes and `LogError` called; `WorkStart("x", [])` → maximum 1; non-existing folder → maximum 1; `WorkFinish` → `StatusText` "Finished". |
| T5 | **[MED]** | 1 can it fail | `ConvertToMd_ExporterThrows_ErrorShownAndNotBusy` and `ConvertToMd_PickerCancelled_...` assert `IsBusy` is false at the end, but nothing proves it was ever true. If the ViewModel stopped setting `IsBusy` (or the `finally` reset were deleted together with the set), both stay green. The spec example "`IsBusy` true during the export" is not tested. | In `ConvertToMd_PathChosen_ExportsAndShowsPath`, make the exporter substitute record `_state.IsBusy` when called (`.Returns(_ => { seen = _state.IsBusy; return Task.CompletedTask; })`) and assert `seen` is true and the final value false. |
| T6 | **[MED]** | missing examples | Not covered, same as `review.md` Q5: `AddFolder` with no profile selected (warning, `FolderProfileViewModel` 153-156) and the window title with no profile (`MainWindowViewModel` branch on line 46, 1 of 2). | Two tests. |
| T7 | [LOW] | 4 exact assertions | `SaveAllOrThrow_Unwritable_Throws` uses `Should.Throw<Exception>`: any failure (even a typo in the test setup) satisfies it. | Pin the concrete exception type the runtime gives for "directory where the file should be". |
| T8 | [LOW] | 1 can it fail | `ConvertToMd_PickerCancelled_ExporterNotCreated` also asserts `IsBusy` false, true by default. Harmless, because the first assertion (`CreateMarkdownExporter` not called) carries the test. | Drop the `IsBusy` line or leave it; no action needed. |

## 3. Coverage

Command (2026-12-15, results in the session scratchpad, outside the repo):

```powershell
dotnet test VecTool.Studio.Tests/VecTool.Studio.Tests.csproj --collect "Code Coverage;Format=cobertura" --results-directory <out>
dotnet test UnitTests/UnitTests.csproj --collect "Code Coverage;Format=cobertura" --results-directory <out>
Get-CoverageSummary.ps1 -Path <out> -Base master
```

`VecTool.Studio.Tests`: 24 pass. `UnitTests`: 494 pass, 3 skipped, 5 fail — the 5 known red tests (`review.md` Q2), all in handler tests whose files this branch does not change; their numbers are therefore usable for the changed files. This is the first measurement for the feature, so it is the **baseline** (no earlier report to compare with).

Totals for the assemblies the branch touches (lines / branches):

| Assembly | Lines | Branches |
|---|---|---|
| `VecTool.Studio.ViewModels` | 87.8 % (215/245) | 77.6 % (45/58) |
| `Configuration` | 82.8 % (510/616) | 72.3 % (227/314) |
| `RecentFiles` | 77.5 % (268/346) | 78.5 % (117/149) |
| `Utils` | 71.1 % (27/38) | 83.3 % (10/12) |
| `Core` | 66.3 % (810/1221) | 56.7 % (215/379) |
| `Handlers` | 52.0 % (1101/2118) | 46.7 % (326/698) |
| `Vectool.UI` (WinForms) | 32.4 % (1052/3247) | 18.4 % (139/756) |

### Risk table (uncovered ranges of changed code)

| Location | What the code does | Risk if wrong | Severity | Proposal |
|---|---|---|---|---|
| `ShellUiSink.cs:47-61` | `ShowMessage` fire-and-forget; catch logs a failed dialog | an unobserved exception from a dialog; no log line | `[MED]` | T4 |
| `ShellUiSink.cs:74-77` and null/empty branch (66) | folder count fallback | progress bar with maximum 0 or a crash while enumerating | `[MED]` | T4 |
| `FolderProfileViewModel.cs:154-156` | add folder with no profile | NullReference or a folder added to nothing | `[MED]` | T6 |
| `MainWindowViewModel.cs:63-84` | `Exit`, `About`, the two "comes in a later slice" actions | none to speak of: one-line delegation to seams; replaced in S2 | `[LOW]` — accept: trivial delegation, placeholders that S2 rewrites |
| `MainWindowViewModel.cs` line 100 branch (1/2) | `SelectedProfile ?? "default"` when no profile is selected (cannot happen with folders present, since folders belong to a profile) | none: unreachable in practice | `[LOW]` — accept: guarded by the `HasFolders` check above |
| `UiStateConfig.cs:176-189` (changed line 174) | `uiState.json` placed beside the configured profile file | state file lands in a literal `%AppData%` folder again | `[MED]` | T2 |
| `RecentFilesConfig.cs:59-61` (branch 58) | blank output path falls back to the default | recent files written to the wrong folder | `[MED]` | T2 |
| `VectorStoreConfig.Persistence.cs` 88, 110 (1/4) | default path from `app.config` + `ConfiguredPath` | profiles read or written at the wrong place (the slice's core bug) | `[MED]` | T2 |
| `VectorStoreConfig.Persistence.cs:34-36, 46-48, 74-77, 99-102` | excluded-files loaders; `LoadAll`/`SaveAll` catch blocks | unchanged code, not part of this feature | `[LOW]` — accept: not in the diff |
| `LastSelectionService.cs:45-48, 63-66` | catch blocks that swallow read/write errors | a failing settings file must not block startup | `[LOW]` — accept: moved unchanged, two defensive catches |
| `Utils/MimeTypeProvider.cs:40-42, 48-51, 69-72` | `GetMimeType`/`GetNewExtension`/`GetMdTag` lookup branches | wrong MIME type or md tag for a rare extension | `[LOW]` — accept: unchanged by this branch; the loader path is T1 |
| `FileValidator.cs:94-97` | new `LogError` in the catch, returns false | none (only logging added) | `[LOW]` — accept: log line |
| `OaiUI/MainForm/MainForm.SettingsTab.cs`, `RecentFilesPanel.DataBinding.cs`, `MainForm.Core.cs` | WinForms event handlers touched for the moved classes (using/namespace changes) | no logic changed | `[LOW]` — accept: WinForms has no test seam, change is mechanical |

### Changed files with no coverage data

| File | Risk | Severity | Proposal |
|---|---|---|---|
| `VecTool.Studio/Services/OutputPathSuggester.cs` | logic, already had one defect | `[HIGH]` | T3 |
| `VecTool.Studio/Services/AvaloniaUserInterface.cs` | marshals each handler call to the UI thread exactly once; a call that bypasses `Post` touches UI state from a worker thread | `[MED]` | Accept for S1 with the reason "five one-line posts, manual check passed". If S2 adds logic here, add an Avalonia headless test project (`net10.0-windows`) that also smoke-tests the DI wiring. |
| `VecTool.Studio/Services/ServiceProviderFactory.cs`, `App.axaml.cs`, `MainWindow.axaml.cs`, `Views/MessageDialog.axaml.cs`, `AvaloniaAppShell.cs`, `AvaloniaDialogService.cs` | composition root and view code-behind: a missing registration fails at startup | `[MED]` | Accept: the guided manual check starts the real app and exercises the root and the dialogs (`review.md` §1). A DI smoke test belongs with the headless project above. |
| `VecTool.Studio/Services/ProfileStore.cs`, `MarkdownExporter.cs`, `HandlerFactory.cs` | one-line delegation to tested library code (`SaveAllOrThrow` is tested) | `[LOW]` | Accept: plain delegation. |
| `VecTool.Studio.ViewModels/Seams/I*.cs` | interfaces, no executable lines | `[LOW]` | none |

## 4. Recommended follow-ups

1. T1 (the fix is unprotected) and T3 (logic in an untestable assembly) first.
2. T2, T4, T5, T6: small tests, about a dozen lines each; they fit one Phase 3 task batch.
3. T7 with T1.
4. Carry into S2: the headless Studio test project (AvaloniaUserInterface, DI smoke test), decided when S2's spec is written.

## 5. Re-measured (Phase 3 follow-ups T22-T30, 2026-12-15)

Same command as section 3. `VecTool.Studio.Tests`: 31 pass. `UnitTests`: 511 pass, 3 skipped, 5 fail, exactly the known red set (3 in `MarkdownExportHandlerMockTests`, 2 in `ConvertSelectedFoldersToMDTests`).

| Finding | Status | How it was closed |
|---|---|---|
| T1 | fixed | `MimeTypeProvider.LoadDictionaryFromFile` is `internal` (Utils `InternalsVisibleTo UnitTests`); the test calls it directly after changing the working directory. Red when the read is made relative again (checked, reverted). |
| T2 | fixed | `VectorStoreConfig.ResolveConfigPath` (one default literal, used by `LoadAll`/`SaveAll`/`SaveAllOrThrow`); `UiStateConfig.InferConfigDirectory(string?)` internal; `RecentFilesConfig.FromAppConfig` tests (expanded / blank). Red without `ConfiguredPath.Resolve` in `RecentFilesConfig` (checked, reverted). |
| T3 | fixed | Naming and branch lookup moved to `Core/Helpers/OutputNaming.cs` (12 tests); `OutputPathSuggester` is wiring only. The Studio save dialog suggestion is still to be confirmed by the user (re-run of the manual check). |
| T4 | fixed | 4 new `ShellUiSink` tests (dialog throws, no folders, missing folder, `Finished`). |
| T5 | fixed | `ConvertToMd_PathChosen_IsBusyDuringExportAndNotAfter`; red when `IsBusy = true` is removed (checked, reverted). |
| T6 | fixed | `AddFolder_NoProfileSelected_WarnsAndSavesNothing`, `WindowTitle_NoProfile_ShowsVersionOnly`. |
| T7 | fixed | `SaveAllOrThrow_Unwritable_Throws` pins `UnauthorizedAccessException`. |
| T8 | accepted | harmless, left as is. |

Totals now (lines / branches): `VecTool.Studio.ViewModels` 95.1 % (233/245) / 84.5 %; `Configuration` 82.7 % / 73.5 %; `Core` 68.5 % / 60.3 %; `Utils` 71.8 % / 83.3 % (was 71.1 %); `RecentFiles` unchanged.

Remaining uncovered, accepted: `MainWindowViewModel.cs:63-84` (delegation to seams, replaced in S2), `ShellUiSink.cs:56` (the `Task` continuation line of the logged catch), `OutputNaming.cs:63-66` (the real `GitRunner` default, needs a Git repo; covered by the manual check), `RecentFilesConfig.cs:59-61` (defensive second blank check after `Resolve`, unreachable for blank input since `Resolve` returns null first), catch blocks in `VectorStoreConfig.Persistence.cs` and `LastSelectionService.cs` (unchanged/moved code). `OutputPathSuggester.cs` still has no coverage data: it is wiring now (accepted).

