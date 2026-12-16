# Manual check — Avalonia parity S4 (Recent Files tab + watched folders)

Spec §5 "Guided manual check". The user operates Studio; Claude prepared the data and checks logs and files afterwards.

## Preparation (Claude)

- Build: `dotnet build VecTool.sln` green (T22). Neither Studio nor WinForms is running.
- Scratch folders (Generated folder, per the manual-check rule):
  - watched folder: `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched\`
  - drag-out target: `%APPDATA%\VecTool\Generated\vt-manual-check-s4\drop-target\`
- Backups (approved and made 2026-12-16, sizes equal to the originals: 5045 / 6958 bytes): `%APPDATA%\VecTool\vectorStoreFolders.json.s4-backup`, `%APPDATA%\VecTool\Generated\recentFiles.json.s4-backup`.
- State that can change the steps: none queued. Do not start WinForms during the check: its save trims `recentFiles.json` to 30 entries.

## Steps (user)

1. Start Studio: `dotnet run --project VecTool.Studio/VecTool.Studio.csproj --no-build`.
   - Expected: the **Recent Files** tab is first and selected, it shows the real list, the status line says `N files`. 
   - ok
2. Click the **Size** header, then **Generated**.
   - Expected: sorted by value (e.g. `95.0 KB` before `900.0 KB` ascending), not as text.
   - ok
3. Open the project drop-down.
   - Expected: first item "All projects" (report it if the first item is an empty row), then the profile names. Pick a profile → only its rows; pick "All projects" → all rows.
   - when I select a specific project, All projects disappear from the top row. still clicking on the empty row select all rows.
   - only projects having actual files listed in the table should appear in the filter dropdown. (IMHO)
   - otherwise works
4. Type part of a file name in **Filter**. Expected: only matching rows. Clear it.
   - ok, filter box should have a clear "x" button in the box or besides
5. **Main** tab: type `vt-s4-check`, **Create**. Then **Add Watched Folder...** → pick `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched`.
   - Expected: the path shows in the **Watched folders** list.
   - ok, but %APPDATA% like variables should be handled
6. Back to **Recent Files**. Run in PowerShell:
   `$w="$env:APPDATA\VecTool\Generated\vt-manual-check-s4\watched"; New-Item -ItemType Directory -Force "$w\bin" | Out-Null; Set-Content "$w\note.md" "# note"; Set-Content "$w\x.txt" "x"; Set-Content "$w\bin\x.md" "# x"`
   - Expected within ~1 s: row `note.md`, Project `vt-s4-check`. No row for `x.txt` or `bin\x.md`.
   - ok
7. Run: `Add-Content "$env:APPDATA\VecTool\Generated\vt-manual-check-s4\watched\note.md" "more"`.
   - Expected: still one `note.md` row, its time/size updated.
8. Click another row, then right-click `note.md`.
   - Expected: `note.md` becomes the selected row. Try **Copy path to clipboard** (paste somewhere: full path), **Show in Explorer** (Explorer opens with `note.md` selected), **Open file in default app** (opens).
   - ok
9. Double-click a row: the file opens. Double-click a column header: nothing opens.
   - ok
10. Right-click `note.md` → **Remove from recent list**.
    - Expected: the row disappears, the file stays on disk.
    - ok
11. Drag `note.md` from Explorer onto the list.
    - Expected: the row comes back.
    - ok, but filtered list does not accept drop, only unfiltered ok
12. Ctrl+click to select two existing rows, drag them into the `drop-target` folder in Explorer.
    - Expected: both files copied there. Then drag one row into a browser chat window: it shows as an attachment. **Do not send.**
    - ok
13. Close Studio. Run: `Set-Content "$env:APPDATA\VecTool\Generated\vt-manual-check-s4\watched\later.md" "# later"`. Start Studio again (step 1 command).
    - Expected: `later.md` is in the list with Project `vt-s4-check`.
    -ok
14. **Main** tab: select `vt-s4-check`, **Remove** (confirm). Close Studio. Tell Claude it ran.

If something else appears (an error dialog, an exception), stop there and tell Claude the step number.

## Outcome

Run 2026-12-16 16:11–16:36 by the user; checked by Claude from `studio-2026-12-16.log`, `recentFiles.json`, `vectorStoreFolders.json`.

- Log: "Watched folder service started" at both starts; "Registered 1 files" at 16:23:25 (step 6: `note.md` only, `x.txt` and `bin\x.md` skipped), 16:25:48 (step 7, the edit), 16:35:30 (step 13, start-up scan: `later.md`). Profile create, add watched folder, remove profile saved. No ERROR, no exception.
- `recentFiles.json`: 25 entries = the 22 of the backup (unchanged) + `watched\note.md` (re-added by the drop of step 11, `sourceFolders` empty because `vt-s4-check` has no source folders), `watched\x.txt` (16:31:04, not from the watcher: added by a drop, see M2) and `watched\later.md`.
- `vectorStoreFolders.json`: `vt-s4-check` is gone; the only difference to the backup is `"WatchedFolders": []` on each profile (the new property, expected).
- Steps 1, 2, 5, 6, 7, 8, 9, 10, 12, 13, 14: as expected.

Findings:

- **M1 (medium, defect): project drop-down "All projects" item is an empty row.** The `ItemTemplate` with `TargetNullValue` is not applied to a `null` item; the placeholder text shows only while nothing is selected. Clicking the empty row works (all rows).
- **M2 (low): drop while a filter is on looks refused.** Most likely the file is added but hidden by the filter (`x.txt` added at 16:31:04 with no log line). No log line exists for a drop, so not provable from the log.
- **M3 (low): no Info log for user commands** (open, show in Explorer, copy path, remove, drop): only failures log. The registrations of step 11 cannot be seen in the log.
- **Requests (user):** R-a project drop-down lists only projects that have rows; R-b clear (x) button in the filter box; R-c environment variables such as `%APPDATA%` handled in folder paths.

## Re-check after T24–T27 (user)

Same backups and scratch folders as above. The test profile was removed in step 14, so it is created again.

R1. Start Studio (step 1 command). Open the project drop-down, pick a project, open the drop-down again.
   - Expected: "All projects" is the first item both times; the list holds only projects that have rows in the table.
R2. Type `zz` in **Filter**, then click the x button in the box.
   - Expected: the filter empties, all rows are back.
R3. **Main** tab: create `vt-s4-check`, **Add Watched Folder...** → pick `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched`.
   - Expected: the list shows `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched`.
R4. **Recent Files** tab. Run: `Set-Content "$env:APPDATA\VecTool\Generated\vt-manual-check-s4\watched\note2.md" "# note2"`.
   - Expected within ~1 s: row `note2.md`, Project `vt-s4-check` (the `%APPDATA%` form is watched).
R5. Type `zzz` in **Filter** (no rows). Drag `vt-s2-check_master_lean_repomix.xml` from `vt-manual-check-s4\drop-target` in Explorer onto the empty list.
   - Expected: copy cursor (not "no entry"); status `0 files (added 1, hidden by the filter)`. Clear the filter: the row is there.
   - bullshit message, it should be: `1 files (added 1, hidden by the filter)`
R6. **Main** tab: remove `vt-s4-check` (confirm). Close Studio. Tell Claude it ran.


### Re-check outcome (Claude, from the log and `recentFiles.json`)

- R1, R2, R3: as expected (user). R3 log: `AddWatchedFolder` saved, then the scan of the new folder "Registered 1 files" (16:57:44).
- R4: `note2.md` was written at 16:55:31, before the folder was added (16:57:44), so it was registered by the scan of the `%APPDATA%\...` entry, not by a live watcher event. Scan and watcher get the same expanded folder list (`QueueSnapshot`), so the `%APPDATA%` form is proven for both paths of the code, but a live event on it was not observed.
- R5: drop accepted with the filter on ("Added 1 dropped files", 16:58:42 and 17:00:01). The dropped file was `G:\My Drive\Docs\04_Home_Property\Ictus EING-20260701-160558214.pdf` (removed at 16:59:38 and dropped again), not the `drop-target` XML.
  - **M4 (user): status text wrong.** `0 files (added 1, hidden by the filter)` reads as a contradiction; the user expects `1 files (added 1, hidden by the filter)`.
- **M5 (low, found in the log): the scan's log line carries the command's scope** (`cmd=AddWatchedFolder` on a worker line): the LogCtx scope (AsyncLocal) flows into the queued worker task.
- `recentFiles.json`: 27 = the 22 of the backup + `note.md`, `x.txt`, `later.md`, `note2.md`, and the `G:\...pdf` entry. `vectorStoreFolders.json`: `vt-s4-check` removed again.

## Final re-check after T30 (user)

F1. Start Studio. **Main** tab: create `vt-s4-check`, **Add Watched Folder...** → `%APPDATA%\VecTool\Generated\vt-manual-check-s4\watched`.
F2. **Recent Files** tab, then (only now) run: `Set-Content "$env:APPDATA\VecTool\Generated\vt-manual-check-s4\watched\note3.md" "# note3"`.
   - Expected within ~1 s: row `note3.md`, Project `vt-s4-check` (a live watcher event on the `%APPDATA%` form).
F3. Type `zzz` in **Filter**, drag `vt-s2-check_master_lean_repomix.xml` from `vt-manual-check-s4\drop-target` onto the list.
   - Expected: status `0 of N files shown (1 added, hidden by the filter)`.
F4. **Main** tab: remove `vt-s4-check` (confirm). Close Studio. Tell Claude it ran.

### Final re-check outcome (Claude)

- F2: `note3.md` registered by a live watcher event at 17:13:38 ("Registered 1 files", `cmd=` empty: M5 fixed), Project `vt-s4-check`.
- F3: drop logged ("Added 1 dropped files", 17:14:25); status text confirmed by the user (no remark). M4 closed.
- No ERROR, no exception in any run.
- Cleanup (approved): the 6 test entries (`vt-manual-check-s4\...`) removed from `recentFiles.json` (23 left = the 22 of the backup + the user's `G:\...pdf`, kept on request); `vt-manual-check-s4` scratch folder and both `.s4-backup` files deleted. `vectorStoreFolders.json` keeps `"WatchedFolders": []` per profile (expected).

Verdict: T23 and T29 passed.

