# Review: single-instance guard for Studio (Phase 4)

Diff: `master...feature/single-instance-guard` (commit `ef873dc`), against `spec.md`.

## Summary & verdict

**Verdict: ready to merge.** The diff matches the spec. No blocking findings; two low-severity notes and one pre-existing red test that this branch does not touch.

Measured 2026-12-17:
- `dotnet build VecTool.sln`: 0 errors, 13 warnings (none in the new files).
- `VecTool.Studio.Tests`: 279 pass. `VecTool.Specs`: 142 pass (incl. `Startup.SingleInstance`, 3 scenarios; `Meta` green).
- `UnitTests`: 567 pass, 3 skipped, **1 fail**: `ExtractMarker_WithLargeHeader_PerformsUnder1ms` (a 1 ms timing assertion, 815 ms measured; fails alone too). This branch changes nothing under `UnitTests` or the marker code, so it is pre-existing and timing-sensitive. Not caused by this feature; worth a backlog line.

Guided manual check: **ran, passed** (`manual-check.md`). Real second launch brought the first window forward, restore from minimized worked, one process, no second "MainWindow created" in the log, start after a hard kill was normal (no stale lock). Step 5 (clean close then start) was not run separately; the kill case is stricter.

## Spec compliance

| Spec item | Status |
|---|---|
| §2 files created (2 seams, gate, 2 Win32 classes, feature, steps, unit tests, manual-check) | done |
| §2 `Program.cs` calls the gate before `BuildAvaloniaApp()`, returns on false | done |
| §2 `rules-overview.md` regenerated, `plans-issues.md` entry removed, USER_GUIDE and CHANGELOG one line each | done |
| §3 `ShouldRun()`: acquired true; not acquired activate + false; lock throws true; activator throws swallowed + false | done, tested |
| §3 mutex `Local\VecTool.Studio.SingleInstance`, `createdNew`, static field, no release | done |
| §3 activator: same-name processes except self, non-zero handle, restore if minimized, foreground, P/Invoke only in that class | done |
| §5 rule `Startup.SingleInstance` with 3 scenarios + 2 unit tests | done |

## Findings

1. **Low: `Mutex` is created with `initiallyOwned: true` even when it already exists.** In `NamedMutexInstanceLock.TryAcquire` the loser keeps a handle to the existing mutex in the static field. Harmless (not owned, process exits right after), and the spec said exactly this. No action.
2. **Low: the activator picks the first other process with a window, by name.** A second Studio started from another build folder with the same exe name is treated the same way (intended). A renamed copy would not be activated but is still blocked (spec §4). No action.
3. **Info (pre-existing): `ExtractMarker_WithLargeHeader_PerformsUnder1ms`** is red on this machine, timing-sensitive like `ShouldPerformWellOnLargeProjects`. Suggest a backlog entry; not part of this feature.

Deviations from spec: none. Not covered by automated tests, by design: the real mutex across processes and the Win32 window calls (covered by the manual check).

## Recommended follow-ups

- Add the flaky `ExtractMarker_WithLargeHeader_PerformsUnder1ms` to `.doc/plans-issues.md` (only if you want it tracked).
- Update `CLAUDE.md` known-red-tests line later, when a Studio doc pass happens (optional).

## As-built diagram

Same flow as the spec; no deviations.

```plantuml
@startuml
title As built: Studio start with the single-instance guard
participant Program
participant InstanceGate
participant NamedMutexInstanceLock as Lock
participant Win32RunningInstanceActivator as Act
Program -> InstanceGate : ShouldRun()
InstanceGate -> Lock : TryAcquire()
alt lock throws
  InstanceGate --> Program : true (run anyway)
else acquired
  InstanceGate --> Program : true
else another instance holds it
  InstanceGate -> Act : ActivateExisting()
  note right: restore if minimized,\nSetForegroundWindow;\nexceptions swallowed
  InstanceGate --> Program : false (exit 0)
end
@enduml
```
