# Todo: single-instance guard for Studio

Spec: `spec.md`. Branch: `feature/single-instance-guard`. Rule: `Startup.SingleInstance` (feature file `VecTool.Specs/Features/Startup.feature`).

- [x] **1. Seams.** Create `VecTool.Studio.ViewModels/Seams/IInstanceLock.cs` (`bool TryAcquire()`) and `VecTool.Studio.ViewModels/Seams/IRunningInstanceActivator.cs` (`void ActivateExisting()`), as in spec §3.
  - Verification: `dotnet build VecTool.Studio.ViewModels` is green.
- [x] **2. InstanceGate + unit tests.** Create `VecTool.Studio.ViewModels/Startup/InstanceGate.cs` (`ShouldRun()` per spec §3: acquired -> true; not acquired -> activate, false; lock throws -> true; activator throws -> swallowed, false). Add `VecTool.Studio.Tests/Startup/InstanceGateTests.cs` (NUnit + Shouldly + NSubstitute): the activator throwing still returns `false` and does not propagate; `TryAcquire` called exactly once and `ActivateExisting` never on the first-instance path.
  - Verification: `dotnet test VecTool.Studio.Tests --filter "FullyQualifiedName~InstanceGateTests"` passes, count is not 0.
- [x] **3. Rule `Startup.SingleInstance` (Example Mapping).** Create `VecTool.Specs/Features/Startup.feature` with the `Rule:` block (wording from spec §5, the user approves the final text) and the 3 scenarios; add `VecTool.Specs/Steps/StartupSteps.cs` (Shouldly, NSubstitute fakes; new step phrases are the three Given/When/Then lines of the spec, reason: no existing startup vocabulary). Regenerate `.doc/rules-overview.md` with `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test VecTool.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  - Verification: `dotnet test VecTool.Specs --filter "Description=Startup"` passes (count is not 0); `Description=Meta` stays green; `rules-overview.md` lists `Startup.SingleInstance`.
- [x] **4. Win32 mechanisms.** Create `VecTool.Studio/Services/NamedMutexInstanceLock.cs` (`Local\VecTool.Studio.SingleInstance`, static `Mutex` field, `createdNew` is the answer) and `VecTool.Studio/Services/Win32RunningInstanceActivator.cs` (other processes of the same name with a non-zero `MainWindowHandle`; `SW_RESTORE` if minimized; `SetForegroundWindow`; P/Invoke in this class only; never throws).
  - Verification: `dotnet build VecTool.sln` is green (behaviour is proven in task 7).
- [x] **5. Wire into Program.Main.** In `VecTool.Studio/Program.cs` build the gate before `BuildAvaloniaApp()` and return when `ShouldRun()` is false (exit code 0).
  - Verification: `dotnet build VecTool.sln` green; `dotnet test VecTool.sln` has no new failures (known flaky: `ShouldPerformWellOnLargeProjects`).
- [x] **6. Docs.** One sentence in `.doc/USER_GUIDE.md`, one line in `.doc/CHANGELOG.md`; remove the "Two Studio instances overwrite each other's profiles" entry from `.doc/plans-issues.md`.
  - Verification: the three files show exactly those changes in `git diff`.
- [x] **7. Guided manual check (manual, with the user).** Write `manual-check.md` from spec §5 steps (1)-(5) and lead the user through it. No test data needed (no state is written).
  - Verification: `Get-Process VecTool.Studio` shows one process after steps 2 and 3; the first instance's log has no second "MainWindow created" line; after the kill in step 5 a new start runs normally. Outcome recorded in `manual-check.md` and here.
  - Outcome: passed, see `manual-check.md` (step 5 skipped, covered by the kill in step 6).
