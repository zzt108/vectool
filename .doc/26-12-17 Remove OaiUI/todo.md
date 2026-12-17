# TODO — Remove OaiUI follow-ups (F4, F5)

Branch: `chore/remove-oaiui` (PR #7). Source: `review.md` findings F4 and F5 (no `spec.md` for this chore).
F1, F2, F6 are fixed, F3 is left as is, F7 and F8 need no task. Manual check: none (test-only and doc-only changes).

- [x] **T0 — Baseline after the `master` merge.** Run `dotnet build VecTool.sln` and `dotnet test VecTool.sln` before changing anything. A running `VecTool.Studio` locks its `bin` DLLs: close it first.
  - Verification: build succeeds; per-project pass/skip/fail counts are noted here. Stop if anything is red (`ShouldPerformWellOnLargeProjects` is timing-sensitive: rerun once).
  - Done 2026-12-17: build OK; Export.Docx 3, Export.Pdf 3, Studio 190, UnitTests 505 pass + 3 skipped; 0 fail.

- [x] **T1 (F4) — `UnitTests` targets `net10.0`.** In `UnitTests/UnitTests.csproj` change `net10.0-windows7.0` to `net10.0` (all referenced projects are `net10.0`).
  - Verification: `dotnet test UnitTests/UnitTests.csproj` has the T0 counts and no new platform warnings (CA1416).
  - Done: same counts. CA1416 appeared in the ACL test of `FileMarkerExtractorTests`; marked it `[SupportedOSPlatform("windows")]` and `Platform(Include = "Win")` (it used Windows ACLs, so it never worked on Linux). 0 CA1416 left.

- [x] **T2 (F4) — Drop the STA setup.** Delete `UnitTests/AssemblyAttributes.cs` (`Apartment(STA)`, `LevelOfParallelism(1)`).
  - Verification: same counts as T0.
  - Done: same counts.

- [x] **T3 (F4) — Try parallel fixtures.** Add `[assembly: Parallelizable(ParallelScope.Fixtures)]` and run the `UnitTests` suite 3 times. Without this attribute NUnit runs fixtures one by one, so T2 alone changes no timing. Keep it only if all 3 runs are green and the suite is measurably faster; otherwise remove it. Do not add `[NonParallelizable]` to more than a few fixtures to force it.
  - Verification: 3 run results and the durations with and without the attribute are noted here, with the keep/remove decision.
  - Done, **kept**. Without: 31 s (first run), 17 s, 18 s. With: 10 s, 8 s, 9 s. All 6 runs 505 pass, 3 skipped, 0 fail.

- [x] **T4 (F5) — Version shape test.** New `VecTool.Studio.Tests/VersioningShapeTests.cs`, checking the `VecTool.Studio.ViewModels` assembly (same `Directory.Build.props` scheme; the test project cannot reference the `net10.0-windows` app without changing its TFM). Assert `FileVersion` = `{Major}.{PlanId}.{PlanPhase*1000+DayOfYear}.{HHmm}`: four numeric parts, `BuildPart % 1000` in 1..366, `HHmm` a valid time; `AssemblyVersion` = `{Major}.0.0.0` with the same Major. No hard-coded `PlanId`/`PlanPhase` values. `InformationalVersion` is not asserted: `Directory.Build.props` does not set it.
  - Verification: `dotnet test VecTool.Studio.Tests` green; the test fails when an expected part is deliberately broken once.
  - Done: 192 pass; `-p:FileVersion=4.81.1999.2500` made the shape test fail.

- [x] **T5 — Docs and backlog.** `.doc/TESTING.md`: remove the WinForms/STA wording in guideline 1. `.doc/plans-issues.md`: move F4 and F5 to Done (keep an F4 entry for parallel execution if T3 was removed). `CLAUDE.md`: update the test counts in "Known red tests".
  - Verification: `git grep -n -E "WinForms STA|running in STA"` finds nothing outside feature folders and archives.
  - Done: `git grep` finds nothing. `CLAUDE.md` is gitignored; its mirror syncs at the next session start.

- [x] **T6 — Final run.** `dotnet build VecTool.sln` and `dotnet test VecTool.sln`.
  - Verification: all green; counts noted here.
  - Done: build 0 errors; Export.Docx 3, Export.Pdf 3, Studio 192, UnitTests 505 pass + 3 skipped; 0 fail.
