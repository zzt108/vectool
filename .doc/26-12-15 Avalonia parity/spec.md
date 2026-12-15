# Spec — Avalonia parity, architecture + slice S1 (core)

Input: `001 Avalonia parity.md` (parity inventory). Design choice: `roast.md` (option C with fixes F1–F3; F4 dropped by spec review R3). Facts: `facts.md`. Spec review: `spec-review.md` (R1–R21 accepted 2026-12-15, applied below).

## 1. Context & Goal

`VecTool.Studio` (Avalonia) must reach feature parity with `OaiUI` (WinForms). WinForms is retired afterwards: frozen now, deleted later; no shared layer is built for its sake.

Work is sliced, one PR per slice:

| Slice | Content | Spec depth here |
|---|---|---|
| **S1 core** | Architecture skeleton (ViewModels project, seams, tests project), config paths, moved UI-agnostic classes, folder profile select/create, folder selection, last selection, dialogs (pick folder, pick save file, message), Convert to MD end-to-end, real recent files manager (no tab UI) | full |
| S2 actions | Git Changes, File Size Summary, Run Tests, Repomix ×2 + install help, LLM Handoff Pack, LLM Project Overview; adds `PickOpenFileAsync` and `ConfirmAsync` (overwrite confirm) | outline |
| S3 settings | Settings tab: per-profile excluded folders/files, inherit flags, Save/Reset | outline |
| S4 recent files | Recent Files tab: list, filter, context menu, drag out / drop in | outline |
| S5 prompts + about | Prompts tab, rename dialog, About window | outline |

Each later slice gets its own short Phase 1 (spec addendum) → Phase 4 round. Tests: plain NUnit (no Example Mapping, no Reqnroll yet); test names grouped by rule so they can later become Gherkin scenarios.

## 2. Affected Files (S1)

**New project `VecTool.Studio.ViewModels/`** (`net10.0`, references Handlers, Core, Configuration, RecentFiles; package `CommunityToolkit.Mvvm`):
- `VecTool.Studio.ViewModels.csproj`
- `Seams/IDialogService.cs`, `Seams/FileFilter.cs`, `Seams/IHandlerFactory.cs`, `Seams/IMarkdownExporter.cs`, `Seams/IProfileStore.cs`, `Seams/IAppShell.cs`
- `ShellState.cs` (observable status/progress/busy state), `ShellUiSink.cs` (`IUserInterface` that updates `ShellState`)
- `MainWindowViewModel.cs`, `FolderProfileViewModel.cs`

**New project `VecTool.Studio.Tests/`** (`net10.0`, NUnit 4 + Shouldly + NSubstitute; references only `VecTool.Studio.ViewModels`):
- `VecTool.Studio.Tests.csproj`, `FolderProfileViewModelTests.cs`, `MainWindowViewModelTests.cs`, `ShellUiSinkTests.cs`

**`VecTool.Studio/`** (modify):
- `VecTool.Studio.csproj` — reference ViewModels project and RecentFiles; add `App.config`.
- `App.config` (new) — only the keys S1 needs: `vectorStoreFoldersPath`, `excludedFiles`, `excludedFolders`, `recentFiles*` (values as `OaiUI/App.config`, paths per §3.4); no `<startup>` element. Later slices add their keys (`gitAiPrompt` in S2, `prompts*` in S5).
- `MainWindow.axaml` — compiled bindings (`x:CompileBindings="True"`, `x:DataType`), menu renamed to WinForms' groups (File / Actions / Help), profile + folder panel, remove the test button.
- `MainWindow.axaml.cs` — reduced to view code: no `INotifyPropertyChanged`, no commands, no handler calls.
- `Services/AvaloniaUserInterface.cs` — becomes the decorator (Post to UI thread, forward to `ShellUiSink`, incl. `TotalWork`).
- `Services/AvaloniaDialogService.cs` (new), `Services/AvaloniaAppShell.cs` (new), `Services/HandlerFactory.cs` (new), `Services/MarkdownExporter.cs` (new, wraps `MDHandler`), `Services/ProfileStore.cs` (new, wraps `VectorStoreConfig` statics), `Views/MessageDialog.axaml(.cs)` (new: message only; Yes/No added in S2).
- `Services/ServiceProviderFactory.cs` — register `ShellState`, `ShellUiSink`, `AvaloniaUserInterface` as `IUserInterface`, `IDialogService`, `IAppShell`, `IHandlerFactory`, `IProfileStore`, `ILastSelectionService`, the real recent files manager (§3.4), both VMs.
- `Services/NoopRecentFilesManager.cs` — delete.
- `Commands/SimpleCommand.cs` — delete (replaced by toolkit commands).
- `App.axaml.cs` — create `MainWindow` with `MainWindowViewModel` as `DataContext`.

**Moved UI-agnostic classes** (namespace changes, behavior unchanged):
- `OaiUI/Services/LastSelectionService.cs` → `Configuration/Services/LastSelectionService.cs`
- `OaiUI/Config/PerVectorStoreSettings.cs` → `Configuration/VectorStoreConfig/PerVectorStoreSettings.cs`
- `ProgressManager` / `ProgressPanel` are **not** moved: WinForms never instantiates them (dead code), they go with OaiUI (spec review R3).
- Callers to update: `OaiUI/MainForm/MainForm.Core.cs`, `OaiUI/MainForm/MainForm.SettingsTab.cs`, `OaiUI/RecentFiles/RecentFilesPanel.DataBinding.cs`, `UnitTests/Configuration/PerVectorStoreSettingsTests.cs`, `UnitTests/Core/LastSelectionServiceTests.cs`, `UnitTests/Services/LastSelectionServiceTests.cs`.

**Config paths:**
- `Configuration/Helpers/ConfiguredPath.cs` (new) — `Resolve(string? raw)`: trim + `Environment.ExpandEnvironmentVariables`; null/whitespace → null. Tests: `UnitTests/Configuration/ConfiguredPathTests.cs` (new).
- `OaiUI/App.config` — `vectorStoreFoldersPath` → `%APPDATA%\VecTool\vectorStoreFolders.json`. `recentFilesOutputPath` already is `%AppData%/VecTool/Generated`: unchanged, it only starts being expanded.
- `Configuration/VectorStoreConfig/VectorStoreConfig.Persistence.cs` (:55-57 `LoadAll`, :88 `SaveAll`), `Core/Configuration/UiStateConfig.cs` (:174), `Core/Configuration/RecentFilesConfig.cs` — call `ConfiguredPath.Resolve` on the configured value.

**Solution:** `VecTool.sln` — add both new projects.

**Docs:** `CLAUDE.md` (projects list, test command, manual check slot), `.doc/ARCHITECTURE.md` (Studio layering).

## 3. Architecture & Data Flow

### 3.1 Layers

- **VecTool.Studio (net10.0-windows, Avalonia):** views, Avalonia implementations of the seams, DI composition root. The only project that references Avalonia.
- **VecTool.Studio.ViewModels (net10.0):** ViewModels (CommunityToolkit.Mvvm `[ObservableProperty]`, `[RelayCommand]` / async commands with `CanExecute`), seam interfaces, `ShellUiSink`. No Avalonia reference: the compiler keeps UI code out.
- **Libraries (net10.0):** Handlers, Core, Configuration, RecentFiles do the work, unchanged except for the moved classes and the path expansion.

Dependencies only point downwards (SOLID: Dependency Inversion — ViewModels depend on seam interfaces, Studio supplies implementations).

### 3.2 Seams (in the ViewModels project)

```csharp
public interface IDialogService
{
    Task<string?> PickSaveFileAsync(string title, string suggestedPath, IReadOnlyList<FileFilter> filters);
    Task<string?> PickFolderAsync(string title);
    Task ShowMessageAsync(string title, string message, MessageType type);
    // S2 adds PickOpenFileAsync and ConfirmAsync
}

public interface IMarkdownExporter
{
    Task ExportAsync(string outputPath, VectorStoreConfig config);
}

public interface IHandlerFactory
{
    IMarkdownExporter CreateMarkdownExporter();
    // S2 adds one Create method per handler with its per-call args (e.g. rootPath, repoRoot)
}

public interface IProfileStore
{
    Dictionary<string, VectorStoreConfig> LoadAll();
    void SaveAll(Dictionary<string, VectorStoreConfig> profiles); // throws on failure
    VectorStoreConfig CreateDefault();
}

public interface IAppShell
{
    string VersionText { get; }
    void Exit();
}
```

- `null` from a picker means the user cancelled. `suggestedPath` is a full path: the dialog opens in its folder with its file name prefilled.
- `MDHandler.ExportSelectedFoldersAsync` is not virtual (`Handlers/MDHandler.cs:28`), so the ViewModels talk to `IMarkdownExporter`; Studio's `MarkdownExporter` wraps the handler (R2). Same pattern for the S2 handlers.
- `HandlerFactory` constructs handlers with `new` (`MDHandler(ILogger, IUserInterface?, IRecentFilesManager?, IFileSystemTraverser)`, `Handlers/MDHandler.cs:21`), the non-generic `ILogger` from `ILoggerFactory`; DI cannot build `MDHandler` itself (R8).
- `ProfileStore` (Studio) wraps `VectorStoreConfig.LoadAll/SaveAll/FromAppConfig`; `SaveAll` creates the target directory first and rethrows instead of swallowing, so the VM can report a failed save (R5).
- `AvaloniaDialogService` gets the owner window lazily via `Func<TopLevel?>` from `IClassicDesktopStyleApplicationLifetime.MainWindow` (the DI container is built before the window exists, `App.axaml.cs:65-69`); no window → message is logged only, pickers return null (R15).
- `IAppShell`: `Exit()` shuts the desktop lifetime down; `VersionText` comes from Studio's `IVersionProvider` (R7).
- `FileFilter` is a small record (`Name`, `Patterns`) in the ViewModels project.
- `IShellService` (open file/folder, clipboard) is declared in S4, when first used (R20).

### 3.3 Handler → UI channel (fix F1)

- Handlers keep calling `IUserInterface` (`ShowMessage`, `UpdateProgress`, `UpdateStatus`, `WorkStart`, `WorkFinish`, `TotalWork`).
- DI gives handlers `AvaloniaUserInterface`. It Posts each call once to the UI thread (`Dispatcher.UIThread.Post`), then forwards it to `ShellUiSink`.
- `ShellUiSink` (plain C#) updates `ShellState` (`StatusText`, `ProgressValue`, `ProgressMaximum`, `IsBusy`); `MainWindowViewModel` exposes `ShellState` for binding. Nobody depends on the VM, so there is no DI cycle (R1): `ShellState` ← `ShellUiSink` ← `AvaloniaUserInterface` ← `HandlerFactory` ← `MainWindowViewModel` → `ShellState`.
- Progress total, as WinForms (`OaiUI/WinFormsUserInterface.cs:41`): `WorkStart(text, folders)` sets `TotalWork` and `ProgressMaximum` to the number of folders under the selected ones (same counting as WinForms `GetTotalFolders`), `ProgressValue` 0, `IsBusy` true; `UpdateProgress(n)` sets `ProgressValue`; `WorkFinish` resets value and `IsBusy` (R4). No `ProgressManager` (R3).
- `ShowMessage` from a handler becomes `IDialogService.ShowMessageAsync` (fire-and-forget, logged on failure).
- The sink never touches Avalonia types or a dispatcher; tests call it directly (R18).

### 3.4 Configuration

- Studio gets its own `App.config` (`VecTool.Studio.dll.config` at runtime) with the same keys as `OaiUI/App.config`.
- Both configs point the two file paths at `%APPDATA%\VecTool\…`. The readers resolve the configured value through `ConfiguredPath.Resolve` (one shared helper, R11), so `%AppData%` no longer becomes a literal folder.
- Recent files, as OaiUI (`MainForm.Core.cs:57-61`): `RecentFilesConfig.FromAppConfig()` → `Directory.CreateDirectory(OutputPath)` → `FileRecentFilesStore` → `RecentFilesManager` → `Load()`, registered as singleton `IRecentFilesManager` (R16).
- Result: both apps share `vectorStoreFolders.json`, `user-settings.json` (last selection) and `recentFiles.json`. Concurrent runs of both apps can overwrite each other's saves (accepted; WinForms is retiring).

### 3.5 ViewModels in S1

**`FolderProfileViewModel`** (WinForms: `MainForm.VectorStoreManagement.cs`, `MainForm.LastSelection.cs`)
- `Profiles` (names), `SelectedProfile`, `NewProfileName`, `SelectedFolders`.
- Load: `IProfileStore.LoadAll()`; select the last selected profile (`ILastSelectionService`, ordinal match as WinForms :36), else the first, else none. Loading never writes the last selection, not even when the list is empty or the stored name is missing (R13).
- A user-driven change of `SelectedProfile` to an existing profile loads its folders (`FolderPaths ?? []`) and stores it as last selection. A name that is no longer in the dictionary → empty folder list, nothing stored (R17).
- `CreateProfileCommand`: trimmed name; empty → warning "Please enter a name for the new vector store."; duplicate (ordinal, case-sensitive, as WinForms :97, R12) → warning "A vector store named '<name>' already exists."; else new profile from `IProfileStore.CreateDefault()` with no folders, save all, select it, clear the name box, info message "Vector store '<name>' created.". `SaveAll` throws → error message, profile not added (R5).
- `AddFolderCommand`: `PickFolderAsync`; cancel → nothing; already listed (ordinal, as WinForms) → nothing; else add, save the profile; save fails → error message, folder removed again.
- `CurrentConfig`: the selected profile's config, else `IProfileStore.CreateDefault()`.
- `HasFolders` is exposed for the view; the actions do not use it for `CanExecute` (see `MainWindowViewModel`).

**`MainWindowViewModel`**
- Owns `FolderProfileViewModel`; exposes `ShellState`. Action commands' `CanExecute` is `!ShellState.IsBusy` only (actions disabled while a job runs). Missing folders are not a `CanExecute` condition: the action shows a warning, as WinForms (R6).
- Commands: `ExitCommand` (`IAppShell.Exit`), `ConvertToMarkdownCommand`, `AboutCommand` (S1: message with `IAppShell.VersionText`; window in S5), `GetGitChangesCommand` and `FileSizeSummaryCommand` (stubs until S2).
- `ConvertToMarkdownCommand` (WinForms: `MainForm.MenuActions.cs:15-60`): no folders → warning "Please select one or more folders first.", nothing else; suggested path as WinForms (`MainForm.MenuActions.cs:22-27`: `RecentFilesOutputManager.BuildOutputPath` under the Generated folder, sanitized name `{profile}_{branch}`, Codebase_Md) (R14); `PickSaveFileAsync` with a `.md` filter; cancel → nothing; else `CreateMarkdownExporter().ExportAsync(path, CurrentConfig)`; success → info message with the path; exception → logged + error message; `IsBusy` reset in `finally`.
- Window title shows the selected profile and `IAppShell.VersionText` (WinForms `UpdateFormTitle`).
- Commands log inside a LogCtx scope (`CommandName`), via `ILogger<T>` (LogCtx reaches the ViewModels project through Configuration).

### 3.6 Later slices (outline)

- **S2:** one async command per action in `MainWindowViewModel` (or an `ActionsViewModel` if it grows past ~300 lines), each: guard folders → pick path → confirm overwrite where WinForms does → factory → handler seam → message. Adds `PickOpenFileAsync`, `ConfirmAsync` and the Yes/No dialog. Repomix install help as a Studio dialog.
- **S3:** `SettingsViewModel` over `PerVectorStoreSettings`; profile combo shared with `FolderProfileViewModel`.
- **S4:** `RecentFilesViewModel` over `IRecentFilesManager`; drag & drop in view code-behind calling VM methods; new `IShellService` for open/copy (clipboard implemented in Studio, needs a `TopLevel`).
- **S5:** `PromptsViewModel` (file operations moved out of the panel into a Core service), rename dialog, About window.

## 4. Edge Cases & Risks

- **Null / empty:** profile name empty or whitespace → warning, nothing saved. Missing or corrupt `vectorStoreFolders.json` → `LoadAll` returns an empty set (existing behavior, logged); the UI shows no profiles; Convert warns "Please select one or more folders first."; the stored last selection is left untouched.
- **Last selection points to a deleted profile** → fall back to the first profile.
- **Paths:** `%APPDATA%` expansion; unknown variables stay as-is (`ExpandEnvironmentVariables` behavior) → the reader logs the resolved path. The `Generated` folder is created if missing (`Directory.CreateDirectory`, as OaiUI does).
- **Data already on disk:** the current profiles live in `OaiUI/bin/vectorStoreFolders.json`. After S1 both apps read `%APPDATA%\VecTool\vectorStoreFolders.json`: one-time copy, done in the manual check preparation with the user's approval; until then WinForms starts with no profiles. The live recent files list sits in literal `%AppData%` folders today (repo root `%AppData%/VecTool/Generated`, `OaiUI/bin/Debug/net10.0-windows7.0/%AppData%/…`): the manual check preparation copies the newest `recentFiles.json` to `%APPDATA%\VecTool\Generated\` (user approval); the stray folders are left for the user to delete.
- **Startup:** `LastSelectionService`'s constructor calls `Directory.CreateDirectory` outside a try; on Studio's startup path an unwritable `%APPDATA%` would fail DI. Unchanged behavior, accepted; logged by the global exception handler (R21).
- **Concurrency:** UI-thread marshaling happens once (decorator); `ShellState` is only written on the UI thread. Double-click on an action while busy → `CanExecute` false (`IsBusy`). Both apps running at once can overwrite shared JSON files (accepted).
- **Errors:** every async command catches, logs (LogCtx scope with command name) and shows an error message; no `async void` outside view event handlers.
- **Memory leaks:** the decorator holds the sink for the app lifetime (singleton, fine). VMs subscribing to long-lived events unsubscribe on window close.
- **Compiled bindings:** switching to `x:CompileBindings="True"` turns binding typos into build errors (intended).
- **Moved classes:** namespace change breaks the listed OaiUI and UnitTests files until their usings are updated; behavior must stay identical (existing tests must stay green).
- **Known red tests:** the 5 `MarkdownExportHandlerMockTests` failures on master are not in scope; the count must not grow.

## 5. Verification Strategy — Rules & Examples

No Example Mapping (user decision). Plain NUnit tests in `VecTool.Studio.Tests`, named `<Rule>_<Example>`, NSubstitute for `IDialogService`, `IHandlerFactory`, `IMarkdownExporter`, `IProfileStore`, `ILastSelectionService`, `IAppShell`. `VecTool.Studio.Tests` references only the ViewModels project (all `net10.0`; Handlers/Configuration types arrive transitively).

| Rule | Examples (input → expected) | Test file |
|---|---|---|
| Profile.LoadRestoresLast | profiles {A,B}, last = B → B selected, B's folders shown · last = X (missing) → A selected, `SetLastSelectedVectorStore` not called · no profiles → none selected, `SetLastSelectedVectorStore` not called · B with `FolderPaths` null → empty folder list | `FolderProfileViewModelTests` |
| Profile.SelectRemembers | user selects A → `SetLastSelectedVectorStore("A")` | `FolderProfileViewModelTests` |
| Profile.CreateValidates | "  " → warning, `SaveAll` not called · "A" when "A" exists → duplicate warning · "a" when "A" exists → created (ordinal, as WinForms) · " New " → profile "New" saved, selected, name box cleared, info message · `SaveAll` throws → error message, "New" not in the list | `FolderProfileViewModelTests` |
| Profile.AddFolder | picker returns null → nothing saved · returns `C:\r` (new) → added + saved · returns `C:\r` again → not added, not saved · `SaveAll` throws → error message, `C:\r` not in the list | `FolderProfileViewModelTests` |
| Actions.ConvertToMd | no folders → warning, picker not called · save picker cancelled → exporter not created · path chosen → `ExportAsync(path, current config)`, info message with the path · exporter throws → error message, `IsBusy` false · while `IsBusy` → `CanExecute` false | `MainWindowViewModelTests` |
| Shell.ProgressAndStatus | `WorkStart("x", [dir with 2 subfolders])` → `ProgressMaximum` = WinForms' count for that dir, `IsBusy` true · `UpdateProgress(1)` → `ProgressValue` 1 · `UpdateStatus("y")` → `StatusText` "y" · `WorkFinish` → `IsBusy` false, `ProgressValue` 0 | `ShellUiSinkTests` |
| Config.ResolvePath | `%APPDATA%\VecTool\x.json` → `Environment.GetFolderPath(ApplicationData)` + `\VecTool\x.json` · `C:\a\b.json` → unchanged · `"  "` / null → null · `%NOPE%\x` → unchanged | `UnitTests/Configuration/ConfiguredPathTests.cs` |

Existing tests: `dotnet test VecTool.sln` stays at today's baseline (5 known failures), plus the moved-class tests green after the using changes.

**Guided manual check (S1, with the user):**
- Proves: the real Avalonia app loads the shared profiles, restores the last selection, creates a profile, adds a folder, and Convert to MD writes a file that also appears in `recentFiles.json`.
- Preparation: build; back up then copy `OaiUI/bin/vectorStoreFolders.json` to `%APPDATA%\VecTool\` and the newest literal-`%AppData%` `recentFiles.json` to `%APPDATA%\VecTool\Generated\` (user approval); note the current `user-settings.json` to restore later; test profile named `vt-manual-check`, output to `%TEMP%\vt-manual-check`.
- Expected: the profile list matches WinForms'; after restart the last selected profile is preselected; the `.md` file exists and is listed in `%APPDATA%\VecTool\Generated\recentFiles.json`; Studio log shows the LogCtx scope `CommandName=ConvertToMarkdown`; WinForms still starts and shows the same profiles.

## 6. Diagrams

Layers and dependencies (S1):

```plantuml
@startuml
package "VecTool.Studio (Avalonia, net10.0-windows)" {
  [MainWindow.axaml] as View
  [AvaloniaDialogService] as Dlg
  [AvaloniaUserInterface\n(decorator)] as AUI
  [HandlerFactory\nMarkdownExporter, ProfileStore] as HF
}
package "VecTool.Studio.ViewModels (net10.0)" {
  [MainWindowViewModel] as MVM
  [FolderProfileViewModel] as FVM
  [ShellState] as State
  [ShellUiSink] as Sink
  [Seams: IDialogService, IHandlerFactory,\nIMarkdownExporter, IProfileStore, IAppShell] as Seams
}
package "Libraries (net10.0)" {
  [Handlers] as H
  [Core] as C
  [Configuration\n(+ LastSelection, PerVectorStoreSettings,\nConfiguredPath)] as Cfg
  [RecentFiles] as RF
}
[VecTool.Studio.Tests] as T

View --> MVM : binds
MVM --> FVM
MVM --> State
MVM --> Seams
FVM --> Seams
Dlg ..|> Seams
HF ..|> Seams
HF --> H
HF --> AUI : IUserInterface
AUI --> Sink : Post, then forward
Sink --> State : status, progress
H --> C
H --> RF
C --> Cfg
T --> MVM
T --> FVM
T --> Sink
@enduml
```

Convert to MD flow:

```plantuml
@startuml
actor User
participant "MainWindowViewModel" as VM
participant "IDialogService" as D
participant "IHandlerFactory" as F
participant "MarkdownExporter\n(wraps MDHandler)" as H
participant "AvaloniaUserInterface" as AUI
participant "ShellUiSink" as S
participant "ShellState" as St

User -> VM : Actions > Convert to MD
alt no folders selected
  VM -> D : ShowMessageAsync(warning)
else folders selected
  VM -> D : PickSaveFileAsync(suggested path, ".md")
  alt cancelled
    D --> VM : null
  else path chosen
    D --> VM : path
    VM -> F : CreateMarkdownExporter()
    VM -> H : ExportAsync(path, config)
    H -> AUI : WorkStart(folders)
    AUI -> S : forward on UI thread
    S -> St : ProgressMaximum, IsBusy
    loop per file
      H -> AUI : UpdateProgress / UpdateStatus
      AUI -> S : forward on UI thread
      S -> St : ProgressValue, StatusText
    end
    H --> VM : done (file added to recent files)
    VM -> D : ShowMessageAsync(info, path)
  end
end
@enduml
```
