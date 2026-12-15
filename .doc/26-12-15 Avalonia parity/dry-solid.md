# DRY and SOLID analysis — Avalonia parity, slice S1 (Phase 6)

Scope: production code in `git diff master...HEAD` (branch `feature/avalonia-parity-s1`) and the code it duplicates in `OaiUI`, `RecentFiles`, `Core`. Reviewed 2026-12-15. No code was changed.

Abbreviations: DRY = Don't Repeat Yourself, SRP = Single Responsibility, OCP = Open/Closed, LSP = Liskov Substitution, ISP = Interface Segregation, DIP = Dependency Inversion, YAGNI = You Aren't Gonna Need It.

## 1. Summary & verdict

**Verdict: no blockers.** The new MVVM layering is clean: ViewModels depend only on seams (DIP ok), the seams are small (ISP ok), no inheritance was added (LSP not applicable), and each ViewModel has one job (SRP ok). The real findings are **duplication**, almost all of it copied from WinForms on purpose ("same naming as WinForms") and now living twice. Two are worth a task (D1, D2); the rest are accepted or watch-items.

| ID | Severity | Principle | Where | Verdict |
|---|---|---|---|---|
| D1 | **[MED]** | DRY + SRP | `OutputPathSuggester` vs `OaiUI` branch lookup + `SanitizeFileName` | refactor (with T23/T30) |
| D2 | **[MED]** | DRY | `VectorStoreConfig.Persistence.cs` path resolution ×3, plus `UiStateConfig` | refactor (with T24) |
| D3 | [LOW] | DRY | `ShellUiSink.GetTotalFolders` vs `WinFormsUserInterface.GetTotalFolders` | watch: act at the third copy (S2) |
| D4 | [LOW] | DRY | `SaveAll` vs `SaveAllOrThrow` | fold into D2 |
| D5 | [LOW] | DRY | save-with-rollback in `FolderProfileViewModel` (2 users) | accept (YAGNI) |
| D6 | [LOW] | DRY | `RecentFilesOutputManager.SanitizeFileName` (weaker third variant) | note only, pre-existing |

## 2. Findings

### D1 [MED] Branch lookup and file-name sanitizing exist twice
- **Evidence:** `VecTool.Studio/Services/OutputPathSuggester.cs` `GetCurrentBranchNameAsync` is line-for-line the WinForms `OaiUI/MainForm/MainForm.GitOperations.cs:36` (same two git strategies, same `catch { return "unknown"; }`). `OutputPathSuggester.SanitizeFileName` is a copy of `OaiUI/MainForm/MainForm.Utilities.cs:17` (its comment says "Mirrors"). WinForms calls the sanitize+branch pair in 5 places (`MainForm.MenuActions.cs`).
- **Why it matters:** the swallowed exception (review Q4) and any naming fix must now be made twice, and the two can drift so WinForms and Studio suggest different file names for the same profile.
- **SRP:** `OutputPathSuggester` does naming rules, a Git call and the Generated-folder layout in one class; that is also why it has no tests (T3).
- **Proposal:** one `net10.0` library class (home: `RecentFiles` or `Core`, where `RecentFilesOutputManager` and `GitRunner` already live) with `SanitizeFileName` and a `Func<string, Task<string>>`/small interface for the branch lookup. Studio's `OutputPathSuggester` keeps only the wiring. WinForms switches to it in the same task or later.
- **Cost:** moderate. Studio part is the planned T23 anyway. Switching WinForms touches 5 call sites that only the user can run by hand.
- **Benefit:** one place to fix and test; T23 and T30 get written once.
- **Recommendation:** extend T23 with the shared home; switch WinForms in the same PR only if the user will re-run a WinForms export, otherwise log a backlog item.

### D2 [MED] Config path resolution repeated four times
- **Evidence:** `Configuration/VectorStoreConfig/VectorStoreConfig.Persistence.cs` lines 56, 88, 110: `configPath ?? ConfiguredPath.Resolve(AppSettings["vectorStoreFoldersPath"]) ?? @"..\..\..\..\..\vectorStoreFolders.json"` in `LoadAll`, `SaveAll`, `SaveAllOrThrow`. `Core/Configuration/UiStateConfig.cs:174` reads the same key again.
- **Why it matters:** this exact line was the origin of the `%AppData%` bug of this slice (a reader that skipped the expansion). Four copies mean the next reader can forget it again.
- **Proposal:** a private/internal `ResolveConfigPath(string? configPath)` next to `ConfiguredPath` (or a public `VectorStoreConfig.ConfiguredFilePath`) used by all four; the default literal lives in one place.
- **Cost:** low, mechanical, covered by the existing persistence tests. **Benefit:** the bug class can no longer recur silently, and T24 needs one test instead of four.
- **Recommendation:** do it together with T24.

### D3 [LOW] `GetTotalFolders` copied
`ShellUiSink.GetTotalFolders` (comment: "Same counting as WinFormsUserInterface") duplicates the WinForms version. Two copies, different assemblies (`OaiUI` cannot reference the ViewModels project). **Accept now**; when S2 adds a handler that counts work the same way, move it into `Handlers` (which both UIs reference).

### D4 [LOW] `SaveAll` / `SaveAllOrThrow`
`SaveAll` is `SaveAllOrThrow` plus try/catch and no `CreateDirectory`. After D2, `SaveAll` can call `SaveAllOrThrow` inside its catch. Pure tidy-up; WinForms behaviour (no folder creation) would change slightly, so only do it if that is acceptable.

### D5 [LOW] Save-with-rollback pattern
`CreateProfileAsync` and `AddFolderAsync` both do "mutate, `SaveAll`, on exception undo + log + error dialog". Two users: **accept** (YAGNI). Extract when a third profile action (rename, delete, remove folder) arrives.

### D6 [LOW] `RecentFilesOutputManager.SanitizeFileName`
A third, simpler sanitizer (no collapsing, no trim). Pre-existing, not touched by this branch; D1's shared helper is the natural place to fold it in later.

## 3. Checked and fine (no finding)
- **DIP:** `MainWindowViewModel` / `FolderProfileViewModel` take only seams and `ILogger<T>`. `HandlerFactory` and `MarkdownExporter` use `new MDHandler(...)`, with the reason documented (non-generic `ILogger`, non-virtual method): a justified exception.
- **ISP:** `IDialogService`, `IProfileStore`, `IAppShell`, `IOutputPathSuggester` each have 1-3 members, all used by their single consumer.
- **OCP:** a new action is a new command plus one menu item; no switch to edit. The two "later slice" placeholders are deliberate.
- **`AvaloniaUserInterface`:** five one-line `Post` wrappers are a decorator, not duplication.

## 4. Proposed follow-up tasks
1. Extend **T23** (and T30): shared sanitize + branch-lookup class (D1).
2. Extend **T24**: single `ResolveConfigPath` for the four readers (D2, optionally D4).
3. Backlog (`.doc/plans-issues.md`): D3 move `GetTotalFolders` at S2; D5 extract rollback helper at the third profile action; D6 fold the third sanitizer into the shared one.
