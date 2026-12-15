# Todo — Avalonia parity, slice S1

Spec: `spec.md` (§ refs below). Tests are plain NUnit, no Example Mapping; rule names from spec §5. Baseline before starting: 486 pass, 3 skipped, 5 known red (`MarkdownExportHandlerMockTests`); the count of failures must not grow. Build: `dotnet build VecTool.sln`.

Note for T3: WinForms keeps today's swallowing `VectorStoreConfig.SaveAll`. For Studio, `ProfileStore.SaveAll` needs a throwing variant, so T3 adds `SaveAllOrThrow` (creates the parent folder, no catch) next to it; `SaveAll` stays unchanged in behavior.

## A. Config paths (libraries)

- [x] **T1 `ConfiguredPath` helper** — `Configuration/Helpers/ConfiguredPath.cs` (`Resolve`), tests `UnitTests/Configuration/ConfiguredPathTests.cs` (rule Config.ResolvePath: 4 examples).
  Verification: `dotnet test UnitTests/UnitTests.csproj --filter ConfiguredPathTests` green.
- [x] **T2 Use it in readers** — `Core/Configuration/UiStateConfig.cs` (:174), `Core/Configuration/RecentFilesConfig.cs` (`FromAppConfig` only, before validation).
  Verification: build green; existing `UnitTests` for both configs still green.
- [x] **T3 `VectorStoreConfig` persistence** — `VectorStoreConfig.Persistence.cs`: `LoadAll`/`SaveAll` resolve the configured value via `ConfiguredPath` (not the explicit `configPath` argument); add `SaveAllOrThrow` (creates parent dir, rethrows).
  Verification: existing persistence tests green; new test: `SaveAllOrThrow` to a missing folder creates it and writes the file.
- [x] **T4 `OaiUI/App.config`** — `vectorStoreFoldersPath` → `%APPDATA%\VecTool\vectorStoreFolders.json`; `recentFilesOutputPath` unchanged.
  Verification: build green; `dotnet test UnitTests` at baseline.

## B. Moved classes

- [x] **T5 Move `LastSelectionService`** → `Configuration/Services/`, namespace per spec §2; update the 3 callers listed (OaiUI ×2 incl. `MainForm.Core.cs`, `RecentFilesPanel.DataBinding.cs`) and the 2 test files.
  Verification: `dotnet build VecTool.sln` green; `LastSelectionServiceTests` (both files) green.
- [x] **T6 Move `PerVectorStoreSettings`** → `Configuration/VectorStoreConfig/`; update `MainForm.SettingsTab.cs`, `MainForm.Core.cs`, `PerVectorStoreSettingsTests.cs`.
  Verification: build green; `PerVectorStoreSettingsTests` green.

## C. ViewModels project (test first, no Avalonia)

- [x] **T7 Skeleton projects** — `VecTool.Studio.ViewModels` (`net10.0`, `CommunityToolkit.Mvvm`, refs Handlers/Core/Configuration/RecentFiles) and `VecTool.Studio.Tests` (NUnit 4.4.0, Shouldly 4.3.0, NSubstitute 5.3.0, NUnit3TestAdapter 6.0.1, Microsoft.NET.Test.Sdk 18.0.1, refs only ViewModels); both added to `VecTool.sln`.
  Verification: `dotnet build VecTool.sln` green; `dotnet test VecTool.Studio.Tests` runs (0 tests, no error).
- [x] **T8 Seams** — `IDialogService`, `FileFilter`, `IMarkdownExporter`, `IHandlerFactory`, `IProfileStore`, `IAppShell` (spec §3.2 signatures; `MessageType` from Handlers).
  Verification: build green.
- [x] **T9 `ShellState` + `ShellUiSink`** — observable state, sink implements `IUserInterface`, no dispatcher; `WorkStart` counts folders as WinForms `GetTotalFolders`. Tests `ShellUiSinkTests` (rule Shell.ProgressAndStatus, 4 examples; compare the count with `OaiUI/WinFormsUserInterface.cs:113`).
  Verification: `dotnet test VecTool.Studio.Tests --filter ShellUiSinkTests` green.
- [x] **T10 `FolderProfileViewModel` — load & select** — `Profiles`, `SelectedProfile`, `SelectedFolders`, load restores last selection (never writes it), user selection stores it. Tests (rules Profile.LoadRestoresLast ×4, Profile.SelectRemembers).
  Verification: filter `FolderProfileViewModelTests` green for these rules.
- [x] **T11 `FolderProfileViewModel` — create profile** — `NewProfileName`, `CreateProfileCommand`, messages as spec §3.5. Tests (rule Profile.CreateValidates ×5).
  Verification: tests green.
- [x] **T12 `FolderProfileViewModel` — add folder** — `AddFolderCommand`, `CurrentConfig`, `HasFolders`. Tests (rule Profile.AddFolder ×4).
  Verification: tests green.
- [x] **T13 `MainWindowViewModel`** — exposes `FolderProfileViewModel` + `ShellState`; `ExitCommand`, `AboutCommand`, stub commands, `ConvertToMarkdownCommand` (suggested path as WinForms `MainForm.MenuActions.cs:22-27`, `.md` filter, try/catch/finally, LogCtx scope `CommandName=ConvertToMarkdown`), window title. Tests `MainWindowViewModelTests` (rule Actions.ConvertToMd ×5).
  Verification: whole `VecTool.Studio.Tests` green.

## D. Studio (Avalonia)

- [x] **T14 Project wiring** — `VecTool.Studio.csproj` refs (ViewModels, RecentFiles), new `App.config` (spec §2 keys only, no `<startup>`), delete `Commands/SimpleCommand.cs` and `Services/NoopRecentFilesManager.cs`.
  Verification: builds once T15–T18 are in (compile errors from the deleted files are fixed there); `App.config` copied as `VecTool.Studio.dll.config` in `bin`.
- [x] **T15 Seam implementations (non-UI)** — `Services/ProfileStore.cs` (uses `SaveAllOrThrow`), `Services/MarkdownExporter.cs`, `Services/HandlerFactory.cs` (`new MDHandler(...)` with `ILoggerFactory`), `Services/AvaloniaAppShell.cs`.
  Verification: `dotnet build VecTool.Studio` green.
- [x] **T16 Decorator** — `Services/AvaloniaUserInterface.cs`: Post to UI thread once, forward to `ShellUiSink` incl. `TotalWork`.
  Verification: build green; no direct handler → VM reference remains (`grep` for `MainWindow` in the file is empty).
- [x] **T17 Dialogs** — `Services/AvaloniaDialogService.cs` (lazy `Func<TopLevel?>`, no window → log only / null), `Views/MessageDialog.axaml(.cs)` (message only).
  Verification: build green.
- [x] **T18 Composition root + window** — `ServiceProviderFactory.cs` registrations (spec §2), `App.axaml.cs` (DataContext), `MainWindow.axaml` (compiled bindings, File / Actions / Help menu, profile + folder panel, no test button), `MainWindow.axaml.cs` reduced to view code.
  Verification: `dotnet build VecTool.sln` green with no binding warnings; `dotnet run --project VecTool.Studio` starts and the DI container resolves (window shows, log has no startup exception).

## E. Wrap-up

- [x] **T19 Docs** — `CLAUDE.md` (projects list, test command, manual check slot), `.doc/ARCHITECTURE.md` (Studio layering), `ChangeLog.md` entry.
  Verification: the documented commands run as written.
- [x] **T20 Full regression** — `dotnet test VecTool.sln`.
  Verification: failures still exactly the 5 known (3 `MarkdownExportHandlerMockTests`, 2 `ConvertSelectedFoldersToMDTests`) (the timing-sensitive `ShouldPerformWellOnLargeProjects` may flake: rerun once); new tests all green.
- [x] **T21 Guided manual check (manual, with the user)** — per spec §5: preparation (backup + copy `vectorStoreFolders.json` and newest `recentFiles.json`, note `user-settings.json`, test profile `vt-manual-check`, output `%TEMP%\vt-manual-check`), `manual-check.md`, user runs Studio.
  Verification: the `.md` file exists, is listed in `%APPDATA%\VecTool\Generated\recentFiles.json`, Studio log shows `CommandName=ConvertToMarkdown`, WinForms still starts with the same profiles.

## F. Follow-ups from the test review (Phase 5, `test-quality.md`)

Order: T1 first (the fix is unprotected), then T3, T2, then the small tests. Each task ends green (`dotnet test` of the touched project, failures still exactly the known red set).

- [x] **T22 Order-independent `MimeTypeProvider` loader test (finding T1)** — make `LoadDictionaryFromFile` testable without the static cache (`internal` + `InternalsVisibleTo`, or a base-directory parameter); replace `UnitTests/Handlers/MimeTypeProviderWorkingDirTests.cs` with a test that changes the working directory and loads from the app folder. Pin the exception type in `SaveAllOrThrow_Unwritable_Throws` (finding T7) in the same pass.
  Verification: the new test is green in the full `UnitTests` run, and red in the full run when `Utils/MimeTypeProvider.cs` is temporarily changed back to a relative read (revert afterwards, working tree clean).
- [x] **T23 Make output path naming testable (finding T3)** — move the pure part of `VecTool.Studio/Services/OutputPathSuggester.cs` (sanitize, `{profile}_{branch}` naming, `"unknown"` fallback, Generated folder join) into a `net10.0` library, the Git branch lookup stays behind the existing seam or a `Func<Task<string>>`. `OutputPathSuggester` keeps only the wiring. Tests with examples: `"my/profile"` → `my_profile`, `"a__b"` → `a_b`, null/blank → fallback, branch `"unknown"`. Phase 6 (D1, decided): the new library class holds `SanitizeFileName` and the branch lookup (copy of `OaiUI` `MainForm.GetCurrentBranchNameAsync`); only Studio uses it now, WinForms keeps its own copies (backlog item, no `OaiUI` change).
  Verification: new tests green; `dotnet build VecTool.sln` green; Studio save dialog still suggests `<Generated>\<profile>_<branch>_...md` (quick check with the user, or part of a re-run of the manual check).
- [x] **T24 Config path wiring tests (finding T2)** — `RecentFilesConfig.FromAppConfig` with a fake `IAppSettingsReader` returning `%APPDATA%\x` → `OutputPath` expanded; blank → default. For `UiStateConfig.InferConfigDirectory` and the default-path branch of `VectorStoreConfig.LoadAll/SaveAllOrThrow`: add an optional parameter like `configPath` and test with `%APPDATA%`, or record "accepted: covered by the manual check" in `test-quality.md` if a parameter is too invasive. Phase 6 (D2): first add one `ResolveConfigPath(string? configPath)` (default literal in one place) used by `VectorStoreConfig.LoadAll/SaveAll/SaveAllOrThrow` and `UiStateConfig`; the tests above then target it. Optionally let `SaveAll` call `SaveAllOrThrow` only if WinForms behaviour (no folder creation) stays acceptable.
  Verification: tests green; with `ConfiguredPath.Resolve` removed from `RecentFilesConfig` the new test goes red (temporary, revert).
- [x] **T25 `ShellUiSink` tests (finding T4)** — in `VecTool.Studio.Tests/ShellUiSinkTests.cs`: dialog service throws → no exception escapes and an error is logged; `WorkStart("x", [])` → `ProgressMaximum` 1; non-existing folder → `ProgressMaximum` 1; `WorkFinish` → `StatusText` "Finished".
  Verification: `dotnet test VecTool.Studio.Tests` green, 4 new tests.
- [x] **T26 `IsBusy` during export (finding T5)** — in `MainWindowViewModelTests`: the exporter substitute records `_state.IsBusy` when called; assert true during the call and false afterwards.
  Verification: test green; red if the ViewModel's `IsBusy = true` is temporarily removed (revert afterwards).
- [x] **T27 No-profile examples (finding T6, review Q5)** — `FolderProfileViewModelTests`: add folder with no profile selected → warning "Please select or create a vector store first.", nothing saved. `MainWindowViewModelTests`: no profile → `WindowTitle` is `"VecTool v<version>"`.
  Verification: `dotnet test VecTool.Studio.Tests` green, 2 new tests.
- [x] **T29 Fix the "Known red tests" line (review Q2)** — `CLAUDE.md`: the 5 known failures are 3 in `MarkdownExportHandlerMockTests` (`ExportSelectedFolders_InvalidInput_*` x2, `ExportSelectedFolders_UpdatesUiProgress`) and 2 in `ConvertSelectedFoldersToMDTests` (`*_MultipleFolders_*`, `*_WithSubfolders_*`, also red on `master`); pass count 494. Re-measure first with `dotnet test VecTool.sln`, write the measured numbers. Update the "5 failures" wording in the T20 note of this file too if it names the old set.
  Verification: the CLAUDE.md line matches a fresh `dotnet test VecTool.sln` run; the mirror hook syncs CLAUDE.md (the AiPrompts mirror commit is a separate approved commit).
- [x] **T30 Log the swallowed exception in the branch lookup (review Q4)** — in the code that T23 leaves behind for the Git branch lookup (`GetCurrentBranchNameAsync` in `VecTool.Studio/Services/OutputPathSuggester.cs`): catch, log at Warning with the folder, keep the `"unknown"` fallback. Do it after T23 so it is written once.
  Verification: `dotnet build VecTool.sln` green; if the lookup is testable after T23, a test with a throwing lookup returns `"unknown"` and logs a warning.
- [x] **T28 Re-measure and close** — rerun the Phase 5 coverage command, update the numbers and the risk table in `test-quality.md` (mark T1–T7 fixed), `dotnet test VecTool.sln` shows only the 5 known failures.
  Verification: `test-quality.md` has a "Re-measured" section with the new totals; no new failures.
- [x] **T31 Remove profile (user request after the manual check)** — `IDialogService.ConfirmAsync` (Yes/No `MessageDialog`, false without a window), `FolderProfileViewModel.RemoveProfileCommand` (confirm, save with rollback, select the neighbour or none), "Remove" button in `MainWindow.axaml`. Removes only the profile entry, never the folders. 5 tests (`Remove_*`).
  Verification: `dotnet test VecTool.Studio.Tests` 36 green; user checks the button in Studio (create a throwaway profile, remove it, answer No once).

