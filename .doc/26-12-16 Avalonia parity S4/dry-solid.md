# Phase 6 — DRY and SOLID Analysis: Avalonia parity S4

Scope: production code in `git diff master...HEAD` (Recent Files tab, watched folders, `RecentFiles` library changes), plus the WinForms code it mirrors (`OaiUI/RecentFiles/RecentFilesPanel.*`).

## 1. Summary & Verdict

**Verdict: no blocking finding.** The S4 code is already factored around small pure helpers (`PathUtil`, `ProjectResolver`, `WatchedFileFilter`) and seams (`IWatchedFileSystem`, `IFolderWatcher`, `IFileShellService`, `IUiDispatcher`). What remains is local duplication (DRY, Don't Repeat Yourself) of one piece of knowledge ("how a path becomes a recent-file registration"), repeated command boilerplate, and one dependency direction (a background service depending on a view model).

Recommended now (cheap, covered by existing tests): **D1, D3**. Optional: **D2, S3**. Accept or backlog: D4, D5, S1, S2.

## 2. Findings

| ID | Severity | Principle | Location | Evidence |
|---|---|---|---|---|
| D1 | Medium | DRY | `WatchedFolderService.TryCreateRegistration`, `RecentFilesViewModel.AddDroppedFiles`; also `OaiUI/RecentFiles/RecentFilesPanel.DragDrop.cs:55` | Three places turn a path into a `RecentFileRegistration`: type from `MapExtensionToType(extension, name)`, length via `GetLength` with `IOException`/`UnauthorizedAccessException` → 0, a timestamp. The two Studio copies already differ: the service uses `TimeProvider` / file timestamp, the view model `DateTime.UtcNow` (review F7). |
| D2 | Low | DRY | `RecentFilesViewModel` `OpenFileAsync`, `ShowInExplorerAsync`, `CopyPathAsync`, `RemoveAsync` | Same skeleton four times: LogCtx scope with `CommandName`, `SelectedItem?.FilePath` null check, `try` / `catch` → `LogError` + error dialog with a command-specific text. `FolderProfileViewModel` solved the same thing with `TrySaveAsync`. |
| D3 | Low | DRY | `RecentFilesManager.RegisterGeneratedFile` vs `RegisterGeneratedFiles` | Both do "remove by path (case ignored), add, `EnforcePolicies_NoLock`, `Save`". A change to the replace rule must be made twice. |
| D4 | Low | DRY | `VecTool.Studio/Views/FileTypeBrushConverter.ToBrush` vs `OaiUI/RecentFiles/RecentFilesPanel.DataBinding.cs:85` `GetColorForType`; also size text and display type (`DataBinding.cs:47-56` vs `RecentFileItemViewModel`) | Type → colour table copied (Avalonia `Brushes` vs `System.Drawing.Color`, same colour names). A new `RecentFileType` must be added in both UIs. |
| D5 | Low | DRY | `WatchedFileSystem.EnumerateFiles` (skip folder by name while walking) vs `WatchedFolderService.IsExcluded` (segments of the relative path) | One rule ("a file below an excluded folder name is not listed") in two forms, one for the scan, one for watcher events. They agree today; a change (e.g. glob patterns) must touch both. |
| S1 | Low | SRP (Single Responsibility) | `RecentFilesViewModel` (≈410 lines) | Rows and filters, four file commands, drop registration, refresh coalescing and drag deferral, selection restore. Cohesive around "the list", and D1 + D2 remove about a quarter of it. |
| S2 | Low | SRP | `WatchedFolderService` (≈426 lines) | Snapshot of profiles, serial worker queue (`Enqueue`/`Run`/`_tail`), scan, registration. The worker queue is generic, but it has one user: YAGNI (You Aren't Gonna Need It) says keep it inside. |
| S3 | Low | DIP (Dependency Inversion) / ISP (Interface Segregation) | `WatchedFolderService` and `RecentFilesViewModel` take `FolderProfileViewModel`; `RecentFilesViewModel` takes `WatchedFolderService` | The background service depends on a concrete UI view model, though it only needs `AllProfiles` and `ProfilesChanged`. `RecentFilesViewModel` takes the whole service for one event (`FilesRegistered`). Existing pattern: `ActionRunner` and `ActionsViewModel` also take `FolderProfileViewModel`. |

No findings for OCP (Open/Closed) or LSP (Liskov Substitution): no type switches that grow with features besides D4, no subclass overrides.

## 3. Proposed refactorings

**D1 — one registration factory (recommended).**
A small `RecentFileRegistrationFactory` in `VecTool.Studio.ViewModels/RecentFiles` with `IWatchedFileSystem` and `TimeProvider`: `Create(string path, IReadOnlyList<string> sources, DateTimeOffset? time)` (type from the name, safe length, file timestamp or "now"). The service keeps its "existing entry keeps type and sources" rule and passes them in; `AddDroppedFiles` calls it with "now". Leave the WinForms copy alone (separate UI, being replaced).
Cost: about 30 lines moved, one new class, DI registration. Benefit: one rule; review F7 (`DateTime.UtcNow`) fixed on the way. Existing tests of both callers cover it; add 2–3 tests for the factory.

**D2 — `RunOnSelectedAsync` helper (optional).**
`private async Task RunOnSelectedAsync(string commandName, string failure, Func<string, Task> action)`: scope, null check, `try` / `catch` with log and dialog. Each command keeps its own pre-check (file / folder missing) inside the lambda.
Cost: small; slightly less explicit commands. Benefit: about 40 lines less, one error-handling form. Existing command tests stay valid.

**D3 — single call delegates to batch (recommended).**
`RegisterGeneratedFile(...)` builds one `RecentFileRegistration` (`generatedAtUtc ?? DateTime.UtcNow`) and calls `RegisterGeneratedFiles`. Note: the single call today stores `DateTime.Now` when no time is given; `DateTime.UtcNow.ToLocalTime()` gives the same value.
Cost: trivial. Benefit: one replace rule. Covered by the existing `RecentFilesManager` tests.

**D4 — shared colour table (backlog).**
A `RecentFileTypeColors` table in the `RecentFiles` library returning ARGB values; each UI converts it to its own brush/colour. Worth it only if both UIs live on; accept while WinForms is on its way out.

**D5 — one exclusion check (accept).**
A shared static `IsUnderExcludedFolder(relativePath, names)` could serve both, but the scan prunes while walking (cheaper) and the event check works on one path. Accept; revisit if exclusion becomes pattern-based.

**S1, S2 — accept.** Split only when a second user of the worker queue appears, or the view model grows again after D1/D2.

**S3 — profile source interface (optional).**
`IProfileSource { IReadOnlyDictionary<string, VectorStoreConfig> AllProfiles { get; } event EventHandler? ProfilesChanged; }`, implemented by `FolderProfileViewModel`, injected into `WatchedFolderService` only. Service tests then need no view model. `RecentFilesViewModel` may keep the concrete types (view model to view model, same layer).
Cost: one interface, one constructor, one DI line. Benefit: the service no longer depends on the UI layer.

```plantuml
@startuml
title S3 - before / after
package "before" {
  [WatchedFolderService] as S1
  [FolderProfileViewModel] as V1
  S1 --> V1 : AllProfiles, ProfilesChanged
}
package "after" {
  [WatchedFolderService] as S2
  interface IProfileSource
  [FolderProfileViewModel] as V2
  S2 --> IProfileSource
  V2 ..|> IProfileSource
}
@enduml
```

## 4. Outcome (2026-12-16)

Fixed: D1 (`RecentFileRegistrations.Create`, also review F7), D2 (`RunOnSelectedAsync`), D3 (single register delegates to batch), D5 (`ExcludedFolderRule`). Not taken: D4, S1, S2, S3.

Regression: `UnitTests` 521 pass / 3 skipped / 5 fail (the known ones); `VecTool.Studio.Tests` 190; Docx 3; Pdf 3. No manual check (behaviour unchanged).
