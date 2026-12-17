# Review — Recent Files bundle (Phase 4)

Branch `feature/recent-files-bundle`, compared with `master` (1 docs commit + uncommitted working tree), 2026-12-17.

## Summary & verdict

All five items (A–E) are implemented as the spec describes, every §5 test exists, and the suite is green:

- `dotnet build VecTool.sln`: 0 errors, 14 warnings (none new in the changed files).
- `UnitTests`: 510 pass, 3 skipped, 0 fail. `VecTool.Studio.Tests`: 246 pass, 0 fail.
- Guided manual check: ran twice. Run 1 found that `OpenAs_RunDLL` ignores a quoted path (no dialog); fixed with the spec's
  fallback (unquoted path); run 2 passed all four steps. Step 3 (unreachable share) could only show the "row turns grey" half:
  a non-existent host fails fast, so the "UI stays responsive during a long timeout" half was not observable.

**Verdict: needs one small follow-up before merge.** Column widths (item A) are tied to the view's attach/detach, and the
Recent Files view is detached whenever another tab is selected (F1, F2). Everything else is ready.

## Spec compliance

| Spec item | Status | Note |
|---|---|---|
| A. widths saved on window close, applied on attach, `File` not stored | Partly | F1, F2: only correct while the Recent Files tab stays selected |
| A. `ColumnWidthState` (`ToApply`/`ToSave`, `MinWidth` 20, rounding) | Done | as spec |
| A. `IRecentFilesLayoutStore` + `UiStateLayoutStore` | Done, deviation | load-replace-save lives in a new `UiStateConfig.SaveColumnWidths` (Core), the store is a one-liner (F6) |
| B. `OpenWith` seam, `rundll32 shell32.dll,OpenAs_RunDLL`, menu item, `CanOpenFile` | Done | unquoted path, decided by the manual check |
| C. `BuildOutputPath` without `when`, `OutputNaming.SanitizeFileName`, suffix not sanitized | Done | |
| D. `IsNetworkPath` (UNC by shape, mapped drive via `DriveType`, never throws) | Done | F3: `\\?\X:\` and `//server/` forms count as local |
| D. `ProjectResolver.Create` + instance `Resolve`, static wrapper kept | Done | same results (parameterised equality test) |
| D. `Rebuild(checkNetwork)`, cache, pruning, generation, cancellation, drag deferral, try/catch | Done | F4 (nit) |
| D. `IBackgroundRunner` + `ThreadPoolBackgroundRunner` with `SuppressFlow` | Done | |
| E. F6 dispose replaced / stale / detached `IStorageFile` lists, never while dragging | Done | via a `_staleDragFiles` list, disposed when the drag ends |
| E. F7 `AddDroppedFilesAsync` awaits the error dialog; drop handler `async void` + try/catch | Done | |
| Docs: USER_GUIDE, changelog, backlog | Done, with nits | F5, F7 |
| §5 tests (all rows) | Done | every row has a test; names listed in the diff |

## Findings

### F1 — Widths are not saved when the window is closed on another tab (Medium, bug)

`RecentFilesView.OnDetachedFromVisualTree` unsubscribes from `Window.Closing`. The `TabControl` in `MainWindow.axaml` shows
only the selected tab's content, so selecting any other tab detaches the Recent Files view (the new code relies on this
too: `OnAttachedToVisualTree` re-resolves the drag files "dropped by the detach").

Scenario: resize `Type` → select another tab → close the window. `Closing` has no subscriber, nothing is saved; the next
start shows the widths of an earlier session (or the defaults). Found by reading the code; the manual check never switched tabs.

### F2 — Coming back to the tab resets the widths to the saved ones (Medium, bug)

`OnAttachedToVisualTree` calls `ApplySavedColumnWidths()` on every attach, not only the first one. The columns are the
same objects and still hold the user's widths, but they are overwritten with the file values, which are only written at
window close.

Scenario: resize `Type` → select another tab → back to Recent Files. `Type` jumps back to the width from the last session.

**Fix for F1 + F2 (one task):** apply the saved widths only on the first attach (a flag), and keep the `Closing`
subscription for the window's lifetime (unsubscribe on `Window.Closed`, not on detach). Then re-run manual check step 1
with a tab switch before closing and after resizing.

### F3 — Some network path forms count as local (Low)

`WatchedFileSystem.IsNetworkPath` returns false for `\\?\Z:\...` on a mapped drive and for `//server/share/...` (forward
slashes). Those paths get today's synchronous `FileExists` on the UI thread. Recent file paths are stored as full
backslash paths, so neither form is expected in practice. Proposal: accept (or add both forms and tests if they ever appear).

### F4 — Cache pruning is quadratic (Nit)

`Rebuild` prunes `_networkExists` with `pending.Contains(path, OrdinalIgnoreCase)` per cache key, a list scan. At most
200 × 200 string comparisons on the UI thread: harmless today. Proposal: a case-insensitive `HashSet` of `pending`.

### F5 — Backlog file reformatted, four broken spans (Nit, docs)

`.doc/plans-issues.md` was rewritten with `*   ` list markers (whole-file diff noise) and four places now have bold inside
code, which renders literally: `` `**VecTool.Cli**` ``, `` `**VecTool.Mcp**` ``, `` `**WatchedFolderService.Register**` ``
(+ `` `**lock (_gate)**` ``), `` `**UnitTests**` ``. The items done by this bundle (widths, Open with, `BuildOutputPath`,
sanitizer, rows off the UI thread, F6/F7) were removed from Open but not recorded under **Done**, unlike earlier features.
The empty "From Avalonia parity S1, Phase 6" section was removed correctly (its only item is done).

### F6 — `SaveColumnWidths` moved into Core (Nit, spec deviation, accepted)

The spec put load-replace-save into `UiStateLayoutStore`; it is `UiStateConfig.SaveColumnWidths` in
`Core/Configuration/UiStateConfig.cs` (not in spec §2). Benign: Core owns the file format, and the round-trip test
(`UiStateConfigJsonTests.SaveColumnWidths_KeepsOtherSavedValues`) tests it there. `UiStateConfig.Save` swallows IO errors,
so "never throws" holds.

### F7 — Changelog path (Nit, docs)

Spec §2 and the project `CLAUDE.md` name `ChangeLog.md`; there is no such file at the root. The entry went into
`.doc/CHANGELOG.md`, which is right. Proposal: fix the `Docs:` line of the project `CLAUDE.md`.

### Residual risk (no finding)

- A real slow share (long SMB timeout) was not seen in the manual check. The background check, cancellation and stale
  results are covered by unit tests with a queued `FakeBackgroundRunner`; the risk left is only in `ThreadPoolBackgroundRunner`
  (5 lines) and the real `IUiDispatcher`.
- `_networkCheck` (`CancellationTokenSource`) is never disposed at the end of the view model's life; it is an app-lifetime
  singleton, so this is accepted.
- No memory leaks found: `Closing` is unsubscribed (too eagerly, F1), storage files are disposed, the network cache is
  pruned per rebuild.

## Recommended follow-ups

1. F1 + F2: widths applied once, saved on window close regardless of the selected tab; re-run manual check step 1 with tab switches. (Before merge.)
2. F5: restore `- ` list style in `.doc/plans-issues.md`, fix the four spans, add the bundle's items under **Done**.
3. F7: `CLAUDE.md` docs line → `.doc/CHANGELOG.md`.
4. F3, F4: optional; accept unless touched anyway.

**Decision (user, 2026-12-17):** Phase 5 skipped; follow-ups 1–4 all accepted (F1–F5, F7), F6 accepted as built.
Tasks 15–20 in `todo.md`.

## As-built diagrams

D4 matches the spec diagram. The only addition: the "changed?" test compares with the cache (which the rows were built
from), and a check is also cancelled when the new rebuild has no network files.

```plantuml
@startuml
title D4 — as built (matches spec)
participant "UI thread\nRecentFilesViewModel" as VM
participant "IWatchedFileSystem" as FS
participant "IBackgroundRunner\n(thread pool)" as BG
participant "IUiDispatcher" as D

VM -> VM : Rebuild(checkNetwork: true)\nresolver = ProjectResolver.Create(profiles)
loop each recent file
  VM -> FS : IsNetworkPath(path)
  alt local
    VM -> FS : FileExists(path)
  else network
    VM -> VM : exists = cache ?? true\npending.Add(path)
  end
end
VM -> VM : prune cache to pending\nfilters, ApplyFilters
VM -> VM : cancel previous check\ngeneration++
VM -> BG : Run(CheckNetwork) (only if pending not empty)
loop each root (\\\\server\\share or Z:\\)
  BG -> FS : DirectoryExists(root)
  alt root not listable
    BG -> FS : FileExists(first file)
  end
  BG -> FS : FileExists(other files) (reachable roots only)
end
BG -> D : Post(ApplyNetworkResults) (not cancelled)
D -> VM : ApplyNetworkResults(generation, results)
alt stale generation
  VM -> VM : ignore
else no difference to cache
  VM -> VM : write cache, stop
else difference, dragging
  VM -> VM : write cache, refresh deferred
else difference
  VM -> VM : write cache\nRebuild(checkNetwork: false)
end
@enduml
```

Column widths as built. **Deviation from the spec diagram:** the spec assumed one attach per run; in fact every tab
switch detaches and re-attaches the view (F1, F2, marked red).

```plantuml
@startuml
title A — column widths as built (deviation in red)
actor User
participant RecentFilesView as V
participant ColumnWidthState as S
participant "UiStateLayoutStore" as L
participant "UiStateConfig" as C
database "uiState.json" as J

User -> V : app start (tab attached)
V -> L : LoadColumnWidths()
L -> C : Load()
C -> J : read
V -> S : ToApply(saved, headers)
V -> V : set column widths
V -> V : subscribe Window.Closing
User -> V : resize columns
User -> V : select another tab
V -[#red]> V : detached: unsubscribe Closing (F1)
User -> V : back to Recent Files
V -[#red]> L : attached: LoadColumnWidths() again
V -[#red]> V : user widths overwritten (F2)
User -> V : close window (Closing, only if attached)
V -> S : ToSave(header, ActualWidth)
V -> L : SaveColumnWidths(widths)
L -> C : SaveColumnWidths (Core: load, replace, save)
C -> J : write
@enduml
```
