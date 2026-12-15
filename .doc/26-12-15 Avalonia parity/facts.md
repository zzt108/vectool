# Facts — where the UI orchestration lives in VecTool.Studio

## Requirement and decisions already made

- User (2026-12-15): "az Avalonia UI tudja mindazt, amit a WinForms UI" — VecTool.Studio must reach feature parity with OaiUI.
- WinForms (`OaiUI`) will be **retired** after parity: frozen now, deleted later. No shared layer is built for WinForms' sake.
- Work is **sliced**: S1 core (profile select/create, folder selection, last selection, real dialogs), S2 all Actions menu items, S3 Settings tab, S4 Recent Files tab, S5 Prompts tab + About. Each slice gets its own PR.
- No Example Mapping. Tests: NUnit 4 + Shouldly + NSubstitute.
- Full parity inventory: `001 Avalonia parity.md`.

## Code today

- Shared work is done by `Handlers` / `Core` (e.g. `MDHandler`, `GitChangesHandler`, `FileSizeSummaryHandler`, `RepomixHandler`, `HandoffPackBuilder`, test runner). Both UIs reference them.
- `Handlers/IUserInterface.cs:10` — UI callback the handlers use: `ShowMessage`, `UpdateProgress`, `UpdateStatus`, `WorkStart`, `WorkFinish`. No file/folder picker, no confirm (Yes/No).
- WinForms keeps orchestration in form code-behind: `OaiUI/MainForm/MainForm.MenuActions.cs` (423 lines): SaveFileDialog → construct handler with `new` → await → MessageBox; overwrite confirm at :94; solution lookup + OpenFileDialog at :176-212; Repomix install help form when npx/repomix missing.
- `OaiUI/Panels/PromptsBrowserPanel.cs` (552 lines): file system + `Process.Start` + `File.Copy` directly in the control.
- UI-agnostic code that lives only in OaiUI today (must move or be re-created when WinForms is deleted): `OaiUI/Services/LastSelectionService.cs` (`ILastSelectionService`, `user-settings.json`), `OaiUI/Config/PerVectorStoreSettings.cs`, `OaiUI/Progress/ProgressManager.cs`, `OaiUI/Versioning/*` (duplicated in Studio).
- Studio: `VecTool.Studio/MainWindow.axaml.cs` (357 lines) is "ViewModel-ish": the Window itself implements `INotifyPropertyChanged`, holds `ICommand`s (`Commands/SimpleCommand.cs`, 27 lines), `x:CompileBindings="False"`. `OnConvertToMarkdown` resolves `MDHandler` from DI, uses `Environment.CurrentDirectory` and a `%TEMP%` output path.
- Studio DI: `VecTool.Studio/Services/ServiceProviderFactory.cs` — `IUserInterface → AvaloniaUserInterface` (raises events the window subscribes to), `IRecentFilesManager → NoopRecentFilesManager`, `MDHandler` transient.
- Studio packages: Avalonia 11.3.10 (+Desktop, Fluent, Inter, Diagnostics). No MVVM library, no Avalonia.Headless.
- Studio project references: Configuration, Core, Handlers, LogCtx (not RecentFiles, Constants, Utils).
- `UnitTests/UnitTests.csproj`: `net10.0-windows7.0`, references OaiUI and the libraries; does not reference VecTool.Studio.
- Avalonia dialogs are async (`TopLevel.StorageProvider.SaveFilePickerAsync` / `OpenFolderPickerAsync`); there is no built-in MessageBox.
