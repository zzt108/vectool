# Spec: single-instance guard for Studio

## 1. Context & Goal

Studio keeps its state in `%APPDATA%\VecTool\` (`vectorStoreFolders.json`, `uiState.json`, the recent files list). Each instance loads that state into memory at start and writes whole files back on save, so two running instances overwrite each other: the last writer wins and silently undoes the other's changes (found in the S3b manual check; see `001 two instances overwrite profiles.md`).

Goal: at most one Studio instance runs per Windows user. A second launch finds the running Studio, brings its window to the front and exits without touching any state. This protects every state file at once.

Non-goals: merging or locking the files (rejected: option B, too costly and risky; option C, loses the user's edit and covers only one file); a command-line switch to allow several instances (YAGNI; add it if a real need appears); a mutex per data folder (the data folder is per user already).

Consequence the user should know: a Debug build and the published build can no longer run at the same time. They share `%APPDATA%\VecTool`, which is exactly the collision.

## 2. Affected Files

Create:
- `VecTool.Studio.ViewModels/Startup/InstanceGate.cs`: the decision logic (UI-agnostic, testable).
- `VecTool.Studio.ViewModels/Seams/IInstanceLock.cs`: seam for the OS lock.
- `VecTool.Studio.ViewModels/Seams/IRunningInstanceActivator.cs`: seam for showing the first window.
- `VecTool.Studio/Services/NamedMutexInstanceLock.cs`: `IInstanceLock` over a named `Mutex`.
- `VecTool.Studio/Services/Win32RunningInstanceActivator.cs`: `IRunningInstanceActivator` over Win32 (`ShowWindow`, `SetForegroundWindow`).
- `VecTool.Specs/Features/Startup.feature` and `VecTool.Specs/Steps/StartupSteps.cs`: rule `Startup.SingleInstance`.
- `VecTool.Studio.Tests/Startup/InstanceGateTests.cs`: unit tests for the cases below that are not scenarios.
- `.doc/26-12-17 Single instance guard/manual-check.md` (Phase 3).

Modify:
- `VecTool.Studio/Program.cs`: call the gate before `BuildAvaloniaApp()`; exit with code 0 when it says "do not run".
- `.doc/rules-overview.md`: regenerated.
- `.doc/plans-issues.md`: remove the "Two Studio instances overwrite each other's profiles" entry when done.
- `.doc/USER_GUIDE.md`: one sentence (only one Studio runs; a second start shows the first).
- `.doc/CHANGELOG.md`: one line.

`VecTool.Studio` (Windows) is not referenced by any test project, so everything that can be tested lives in `VecTool.Studio.ViewModels` behind the two seams; the Win32 parts stay thin and are covered by the manual check.

## 3. Architecture & Data Flow

```csharp
public interface IInstanceLock          // VecTool.Studio.ViewModels.Seams
{
    /// <summary>True if this process now owns the lock; false if another process holds it.</summary>
    bool TryAcquire();
}

public interface IRunningInstanceActivator
{
    /// <summary>Brings the other Studio's main window to the front; never throws.</summary>
    void ActivateExisting();
}

public sealed class InstanceGate        // VecTool.Studio.ViewModels.Startup
{
    public InstanceGate(IInstanceLock instanceLock, IRunningInstanceActivator activator);

    /// <summary>True: this is the only instance, start the app. False: another runs, it was activated, exit.</summary>
    public bool ShouldRun();
}
```

`ShouldRun()`:
1. `TryAcquire()` true: return true.
2. `TryAcquire()` false: `ActivateExisting()`, return false.
3. `TryAcquire()` or `ActivateExisting()` throws: the gate must not block the user. A failing lock returns true (run; the old behaviour); a failing activator is swallowed and the gate still returns false.

`NamedMutexInstanceLock`:
- Name `Local\VecTool.Studio.SingleInstance` (session-local, so one per logged-in user session).
- `new Mutex(initiallyOwned: true, name, out createdNew)`; `createdNew` is the answer. No wait, no explicit release: the OS frees the mutex when the process ends (also after a crash, so no stale lock).
- The `Mutex` is kept in a static field for the life of the process (a collected `Mutex` would release the name).

`Win32RunningInstanceActivator`:
- Finds other processes with the current process name (`Process.GetProcessesByName`, excluding the current id) that have a non-zero `MainWindowHandle`.
- If the window is minimized, `ShowWindow(handle, SW_RESTORE)`; then `SetForegroundWindow(handle)`.
- No window yet (the first instance is still starting): do nothing; the user already sees it start.
- P/Invoke is declared in this class only.

`Program.Main`:
```csharp
var gate = new InstanceGate(new NamedMutexInstanceLock(), new Win32RunningInstanceActivator());
if (!gate.ShouldRun()) { return; }
// existing try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); } ...
```
The gate runs before Avalonia and before logging and DI start, so it writes no log (`Debug.WriteLine` at most) and reads no state file.

SOLID: the decision (`InstanceGate`) is separate from the OS mechanisms (two seams); the seams have one method each.

## 4. Edge Cases & Risks

- **Crash of the first instance:** the OS releases the mutex, the next start runs normally. No lock file, so nothing stale on disk.
- **Mutex held but no window found:** the first instance is still starting, or runs without a main window. The second exits silently; the user sees nothing happen. Accepted: the first is visibly starting. If Studio ever runs hidden in the tray, revisit.
- **Process name:** the activator matches by process name. Debug (`VecTool.Studio.exe`) and the published single-file build use the same name; a renamed copy would not be found (no activation, still no second instance, because the mutex name is fixed).
- **Foreground rights:** Windows may refuse `SetForegroundWindow` to a background process; the taskbar button then flashes instead. Acceptable. The second instance was just started by user input, which normally grants the right.
- **Different Windows sessions or users:** `Local\` is per session, so a second user (or an elevated process in another session) gets its own instance. Their data folders differ (`%APPDATA%`), so no collision. An elevated process of the same user and session is in the same `Local\` namespace and is guarded.
- **`AbandonedMutexException`** cannot occur with `createdNew` and no `WaitOne`.
- **Tests and tooling:** nothing in the test projects starts `Program.Main`; `dotnet run` while Studio is open will now exit at once (expected).
- **Exit code:** 0 for the "another instance runs" case.
- **Concurrent start:** two near-simultaneous launches: the OS decides who creates the mutex; the loser sees `createdNew == false`.

## 5. Verification Strategy: Rules & Examples

Example Mapping (decided with the user): one rule.

| Rule ID | New / Changed | Examples (input -> expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Startup.SingleInstance` | New | no other instance -> the app starts, nobody is activated; another instance runs -> that instance is activated and this one does not start; the lock fails with an error -> the app still starts | none | `Startup.feature` |

Rule wording (the user owns it; proposed):
> Only one Studio instance runs per user: a second start brings the running one to the front and does not start; if the lock itself fails, the app starts anyway.

Scenarios (existing step style, Shouldly, `(null)` not needed):
1. `Given no other Studio instance runs / When Studio starts / Then the app starts and no window is activated`
2. `Given another Studio instance runs / When Studio starts / Then the running window is activated and the app does not start`
3. `Given the instance lock fails with an error / When Studio starts / Then the app starts`

Unit tests (`InstanceGateTests`, NUnit + Shouldly + NSubstitute):
- the activator throwing still returns `false` and does not propagate;
- `TryAcquire` is called exactly once, `ActivateExisting` zero times on the first-instance path.

Not unit-testable (Windows API, covered by the guided manual check): the real mutex across two processes, the window restore and focus.

Guided manual check (Phase 3, with the user):
- Test data: none needed (no state is written). Build `dotnet build VecTool.sln`; no Studio running at the start.
- Steps in outline: (1) start Studio, see the window; (2) start a second Studio (same command): no second window appears, the first comes forward; (3) minimize the first, start a second: the first is restored; (4) close the first, start again: a normal start; (5) with the first running, kill it from Task Manager, start again: a normal start (no stale lock).
- Expected proof: `Get-Process VecTool.Studio` shows one process after steps 2 and 3; the log of the first instance has no second "MainWindow created" line.
- Restore: close Studio.

## 6. Diagrams

```plantuml
@startuml
title Studio start with the single-instance guard
start
:Program.Main;
:InstanceGate.ShouldRun();
:IInstanceLock.TryAcquire()\n(named mutex, per user);
if (acquired?) then (yes)
  :build and run Avalonia app;
  stop
else (no, another Studio runs)
  :IRunningInstanceActivator.ActivateExisting()\n(restore + foreground);
  :return, exit code 0\n(no state file is read or written);
  stop
endif
@enduml
```
