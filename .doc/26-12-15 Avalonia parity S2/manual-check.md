# Manual check — Avalonia parity S2 (actions)

Proves: the seven new Studio actions run against real git, `dotnet test` and `npx repomix`, name their files `{profile}_{branch}…`, write non-empty output, and register it in the recent files list.

## Preparation (done by Claude, nothing in your state files changed)

- Test repo (own git repo, branch `master`, one commit + 1 modified + 1 untracked file): `%APPDATA%\VecTool\Generated\vt-manual-check\repo`
  - `src\A.cs`, `src\B.cs`, `.doc\26-12-15 demo\spec.md` (the feature folder), `CLAUDE.md`
  - two solution files `One.sln`, `Two.sln` (empty; for the open-file picker)
- Output folder: `%APPDATA%\VecTool\Generated\vt-manual-check\out`
- Build: `dotnet build VecTool.sln` green; Studio started and showed its window (smoke).
- Repomix: `npx --offline repomix --version` → 1.8.0 (cached).

## Steps (you)

```powershell
dotnet run --project C:\Git\vectool\VecTool.Studio\VecTool.Studio.csproj
```

0. In the profile box type `vt-s2-check`, press **Create**, then **Select Folders...** and pick `%APPDATA%\VecTool\Generated\vt-manual-check\repo`. In every save dialog below go to the `out` folder and press Save (the name must start with `vt-s2-check_master`).
1. **Actions → Get Git Changes** (Ctrl+G). Expected: dialog names `vt-s2-check_master…`; success box lists two paths (git changes + MD export) in `out`.
- OK but keyboard shortcuts are not working
2. **File Size Summary** (Ctrl+F). Expected: success box with the path.
- OK
3. **Run Tests** (Ctrl+T). Expected: a **Select Solution File** open dialog (two `.sln` files; pick `One.sln`), then the save dialog "Save Test Results As..."; the handler reports the result itself (the empty solution may report "no tests" / an error text: that is fine, a file must exist).
- ok, saved to /out
4. **Export to Repomix** (Ctrl+R). Expected: `.xml` name, success box with path and `~N tokens`.
- ok
5. **Repomix Export (Lean)**. Expected: name ends `_lean`, success box.
- ok
6. **LLM Handoff Pack**. Expected: folder picker **starts in** `.doc\26-12-15 demo` (pick it), save dialog name ends `_handoff`; success box says "You are on the base branch…" and "Check the pack for secrets…".
- vt-s2-check_master_handoff_repomix.xml, ok
7. **LLM Project Overview**. Expected: name ends `_overview`, success box.
- vt-s2-check_master_overview_repomix.xml , ok
8. While one action runs (e.g. Run Tests): the Actions menu items are greyed out; after it ends they are enabled again.
- too fast to test
9. Extra, cancel: start any action and press Cancel in the save dialog. Expected: no message, menu enabled again.
- ok
10. Extra, no Repomix: close Studio, run `$env:PATH = ($env:PATH -split ';' | Where-Object { $_ -notmatch 'nodejs' }) -join ';'` in the same PowerShell, start Studio again, **Export to Repomix**. Expected: the install-help message, no success box.
- skipped. does it permanently change nodejs's path?

Do not press: nothing destructive; all output goes to `out`.

## Expected evidence (Claude reads it)

- Files in `out` (git `.md`, codebase `.md`, size `.md`, test results `.md`, `.xml` x4), all non-empty.
- Entries in `%APPDATA%\VecTool\Generated\recentFiles.json`.
- Studio log (`VecTool.Studio\bin\Debug\net10.0-windows\Logs\`) with `CommandName=` scopes for each action.

## Cleanup

- Profile `vt-s2-check` stays in `vectorStoreFolders.json` (shared with WinForms): delete it with **Remove** in Studio if you do not want it.
- Test repo and `out` are deleted only with your approval.

## Outcome

Run 2026-12-15 with the user. Claude read the files, `recentFiles.json` and the Studio log.

| Step | Result |
|---|---|
| 1 Git Changes, 2 File Size, 3 Run Tests (picker + save), 4 Repomix, 5 Lean, 6 Handoff (base-branch note), 7 Overview, 9 Cancel | ok; 8 non-empty files in `out`, 8 entries in `recentFiles.json`, `cmd=` log scopes for every action |
| Keyboard shortcuts (Ctrl+G/F/T/R/M) | **F1: not working.** Cause: `InputGesture` on a `MenuItem` only displays the text. Fixed: `HotKey="Ctrl+X"` Re-checked by the user: passed. |
| 8 Busy greying | too fast to observe; covered by `Commands_DisabledWhileBusy` |
| 10 No Repomix | skipped by the user (the PATH change in that command is session-local, it dies with the PowerShell window) |

**Verdict:** passed, F1 fixed and re-checked, except step 10 (skipped; the install-help path is unchanged WinForms code).
