# Todo — Avalonia parity, slice S1

Spec: `spec.md` (§ refs below). Tests are plain NUnit, no Example Mapping; rule names from spec §5. Baseline before starting: 486 pass, 3 skipped, 5 known red (`MarkdownExportHandlerMockTests`); the count of failures must not grow. Build: `dotnet build VecTool.sln`.

Note for T3: WinForms keeps today's swallowing `VectorStoreConfig.SaveAll`. For Studio, `ProfileStore.SaveAll` needs a throwing variant, so T3 adds `SaveAllOrThrow` (creates the parent folder, no catch) next to it; `SaveAll` stays unchanged in behavior.

## A. Config paths (libraries)

- [ ] **T1 `ConfiguredPath` helper** — `Configuration/Helpers/ConfiguredPath.cs` (`Resolve`), tests `UnitTests/Configuration/ConfiguredPathTests.cs` (rule Config.ResolvePath: 4 examples).
  Verification: `dotnet test UnitTests/UnitTests.csproj --filter ConfiguredPathTests` green.
- [ ] **T2 Use it in readers** — `Core/Configuration/UiStateConfig.cs` (:174), `Core/Configuration/RecentFilesConfig.cs` (`FromAppConfig` only, before validation).
  Verification: build green; existing `UnitTests` for both configs still green.
- [ ] **T3 `VectorStoreConfig` persistence** — `VectorStoreConfig.Persistence.cs`: `LoadAll`/`SaveAll` resolve the configured value via `ConfiguredPath` (not the explicit `configPath` argument); add `SaveAllOrThrow` (creates parent dir, rethrows).
  Verification: existing persistence tests green; new test: `SaveAllOrThrow` to a missing folder creates it and writes the file.
- [ ] **T4 `OaiUI/App.config`** — `vectorStoreFoldersPath` → `%APPDATA%\VecTool\vectorStoreFolders.json`; `recentFilesOutputPath` unchanged.
  Verification: build green; `dotnet test UnitTests` at baseline.

## B. Moved classes

- [ ] **T5 Move `LastSelectionService`** → `Configuration/Services/`, namespace per spec §2; update the 3 callers listed (OaiUI ×2 incl. `MainForm.Core.cs`, `RecentFilesPanel.DataBinding.cs`) and the 2 test files.
  Verification: `dotnet build VecTool.sln` green; `LastSelectionServiceTests` (both files) green.
- [ ] **T6 Move `PerVectorStoreSettings`** → `Configuration/VectorStoreConfig/`; update `MainForm.SettingsTab.cs`, `MainForm.Core.cs`, `PerVectorStoreSettingsTests.cs`.
  Verification: build green; `PerVectorStoreSettingsTests` green.

## C. ViewModels project (test first, no Avalonia)

- [ ] **T7 Skeleton projects** — `VecTool.Studio.ViewModels` (`net10.0`, `CommunityToolkit.Mvvm`, refs Handlers/Core/Configuration/RecentFiles) and `VecTool.Studio.Tests` (NUnit 4.4.0, Shouldly 4.3.0, NSubstitute 5.3.0, NUnit3TestAdapter 6.0.1, Microsoft.NET.Test.Sdk 18.0.1, refs only ViewModels); both added to `VecTool.sln`.
  Verification: `dotnet build VecTool.sln` green; `dotnet test VecTool.Studio.Tests` runs (0 tests, no error).
- [ ] **T8 Seams** — `IDialogService`, `FileFilter`, `IMarkdownExporter`, `IHandlerFactory`, `IProfileStore`, `IAppShell` (spec §3.2 signatures; `MessageType` from Handlers).
  Verification: build green.
- [ ] **T9 `ShellState` + `ShellUiSink`** — observable state, sink implements `IUserInterface`, no dispatcher; `WorkStart` counts folders as WinForms `GetTotalFolders`. Tests `ShellUiSinkTests` (rule Shell.ProgressAndStatus, 4 examples; compare the count with `OaiUI/WinFormsUserInterface.cs:113`).
  Verification: `dotnet test VecTool.Studio.Tests --filter ShellUiSinkTests` green.
- [ ] **T10 `FolderProfileViewModel` — load & select** — `Profiles`, `SelectedProfile`, `SelectedFolders`, load restores last selection (never writes it), user selection stores it. Tests (rules Profile.LoadRestoresLast ×4, Profile.SelectRemembers).
  Verification: filter `FolderProfileViewModelTests` green for these rules.
- [ ] **T11 `FolderProfileViewModel` — create profile** — `NewProfileName`, `CreateProfileCommand`, messages as spec §3.5. Tests (rule Profile.CreateValidates ×5).
  Verification: tests green.
- [ ] **T12 `FolderProfileViewModel` — add folder** — `AddFolderCommand`, `CurrentConfig`, `HasFolders`. Tests (rule Profile.AddFolder ×4).
  Verification: tests green.
- [ ] **T13 `MainWindowViewModel`** — exposes `FolderProfileViewModel` + `ShellState`; `ExitCommand`, `AboutCommand`, stub commands, `ConvertToMarkdownCommand` (suggested path as WinForms `MainForm.MenuActions.cs:22-27`, `.md` filter, try/catch/finally, LogCtx scope `CommandName=ConvertToMarkdown`), window title. Tests `MainWindowViewModelTests` (rule Actions.ConvertToMd ×5).
  Verification: whole `VecTool.Studio.Tests` green.

## D. Studio (Avalonia)

- [ ] **T14 Project wiring** — `VecTool.Studio.csproj` refs (ViewModels, RecentFiles), new `App.config` (spec §2 keys only, no `<startup>`), delete `Commands/SimpleCommand.cs` and `Services/NoopRecentFilesManager.cs`.
  Verification: builds once T15–T18 are in (compile errors from the deleted files are fixed there); `App.config` copied as `VecTool.Studio.dll.config` in `bin`.
- [ ] **T15 Seam implementations (non-UI)** — `Services/ProfileStore.cs` (uses `SaveAllOrThrow`), `Services/MarkdownExporter.cs`, `Services/HandlerFactory.cs` (`new MDHandler(...)` with `ILoggerFactory`), `Services/AvaloniaAppShell.cs`.
  Verification: `dotnet build VecTool.Studio` green.
- [ ] **T16 Decorator** — `Services/AvaloniaUserInterface.cs`: Post to UI thread once, forward to `ShellUiSink` incl. `TotalWork`.
  Verification: build green; no direct handler → VM reference remains (`grep` for `MainWindow` in the file is empty).
- [ ] **T17 Dialogs** — `Services/AvaloniaDialogService.cs` (lazy `Func<TopLevel?>`, no window → log only / null), `Views/MessageDialog.axaml(.cs)` (message only).
  Verification: build green.
- [ ] **T18 Composition root + window** — `ServiceProviderFactory.cs` registrations (spec §2), `App.axaml.cs` (DataContext), `MainWindow.axaml` (compiled bindings, File / Actions / Help menu, profile + folder panel, no test button), `MainWindow.axaml.cs` reduced to view code.
  Verification: `dotnet build VecTool.sln` green with no binding warnings; `dotnet run --project VecTool.Studio` starts and the DI container resolves (window shows, log has no startup exception).

## E. Wrap-up

- [ ] **T19 Docs** — `CLAUDE.md` (projects list, test command, manual check slot), `.doc/ARCHITECTURE.md` (Studio layering), `ChangeLog.md` entry.
  Verification: the documented commands run as written.
- [ ] **T20 Full regression** — `dotnet test VecTool.sln`.
  Verification: failures still exactly the 5 known `MarkdownExportHandlerMockTests` (the timing-sensitive `ShouldPerformWellOnLargeProjects` may flake: rerun once); new tests all green.
- [ ] **T21 Guided manual check (manual, with the user)** — per spec §5: preparation (backup + copy `vectorStoreFolders.json` and newest `recentFiles.json`, note `user-settings.json`, test profile `vt-manual-check`, output `%TEMP%\vt-manual-check`), `manual-check.md`, user runs Studio.
  Verification: the `.md` file exists, is listed in `%APPDATA%\VecTool\Generated\recentFiles.json`, Studio log shows `CommandName=ConvertToMarkdown`, WinForms still starts with the same profiles.
