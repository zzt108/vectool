# Manual check — Avalonia parity S1

Proves: Studio loads the shared profiles, restores the last selection, creates a profile, adds a folder, and Convert to MD writes a file that is listed in `recentFiles.json`.

## Preparation (done by Claude)

- Test data: `%TEMP%\vt-manual-check\src` (3 tiny files), output folder `%TEMP%\vt-manual-check\out`.
- Backups in `%TEMP%\vt-manual-check\backup`: `user-settings.json` (last selection was `Civ6AIExport`), `recentFiles.appdata.json`.
- **Needs approval** (copies into `%APPDATA%\VecTool\`):
  1. `OaiUI\bin\vectorStoreFolders.json` (12 profiles) → `%APPDATA%\VecTool\vectorStoreFolders.json` (file does not exist there yet).
  2. Newest literal-`%AppData%` `recentFiles.json` (repo root `%AppData%\VecTool\Generated\`, 2026-12-15) → `%APPDATA%\VecTool\Generated\recentFiles.json` (overwrites the 2025-10-04 one; backed up above).
- Build: `dotnet build VecTool.sln` (green).

## Steps (user)

1. `dotnet run --project VecTool.Studio/VecTool.Studio.csproj`
2. Check: the profile combo lists the same 12 profiles as WinForms; `Civ6AIExport` is preselected; the title shows `VecTool v… - Civ6AIExport`.
3. Type `vt-manual-check` in the name box, press **Create**. Expected: info box "Vector store 'vt-manual-check' created.", profile selected.
4. Press **Select Folders...**, choose `%TEMP%\vt-manual-check\src`. Expected: the folder appears in the list.
5. **Actions → Convert to MD**. The save dialog opens in the Generated folder with a `vt-manual-check_<branch>…md` name; change the folder to `%TEMP%\vt-manual-check\out`, Save. Expected: progress bar while running, then "Successfully generated file at: …".
6. Close Studio, start it again. Expected: `vt-manual-check` is preselected.
7. Start WinForms (`dotnet run --project OaiUI/Vectool.UI.csproj`). Expected: same profiles, `vt-manual-check` visible.

Do not press: Get Git Changes / File Size Summary (stubs, show "later slice").

## Expected evidence (Claude reads it)

- `.md` file in `%TEMP%\vt-manual-check\out`.
- Entry in `%APPDATA%\VecTool\Generated\recentFiles.json`.
- Studio log has LogCtx scope `CommandName=ConvertToMarkdown`.

## Outcome

Run 2026-12-15 with the user.

| Step | Result |
|---|---|
| 2 profiles, preselection, title | ok |
| 3 create profile | ok |
| 4 add folder | ok |
| 5 Convert to MD | dialog opened in `C:\Git\vectool` instead of Generated: **fixed** (`OutputPathSuggester`), re-run ok. File written and listed in `recentFiles.json` (size field 0). |
| 6 restart, last selection | ok |
| 7 WinForms shows same profiles | ok |

**Finding F1 (pre-existing, not Studio; FIXED in this branch):** root cause `MimeTypeProvider` read its JSON config relative to the working directory (fixed to `AppContext.BaseDirectory`, plus `IsFileValid` now logs). Re-run: `.md` has `totalFiles="3"`. Original symptom: the exported `.md` has `totalFiles="0"` although `src` has 3 files. WinForms produces the same empty output for the same profile (`winforms.md`), so the cause is in the shared export path (traverser / exclusion), not in Studio. Scratch test with the same exclusion lists finds 3 files, so it is not the list itself; root cause open. Goes to the backlog.

**Log:** `VecTool.Studio\bin\Debug\net10.0-windows\Logs\studio-<date>.log` (file target added to Studio `NLog.config`) shows `cmd=ConvertToMarkdown` on the export lines and "Markdown export completed. 3 files". Remaining noise: ERROR "No ignore patterns found" for folders without `.gitignore` (pre-existing). `fileSizeBytes` in `recentFiles.json` is still 0 (backlog).

**Verdict: passed.**

## Clean up

Restore `user-settings.json` from the backup (last selection `Civ6AIExport`); remove the `vt-manual-check` profile and test files only with approval.

## Re-check after follow-ups (T23, T31)

Run 2026-12-15 with the user; verdict **passed**.

| Step | Result |
|---|---|
| Convert to MD: suggested name `<profile>_<branch>_...md` under Generated (naming now from `OutputNaming`) | ok |
| Remove button: throwaway profile, Remove → No (profile stays), Remove → Yes (profile gone, folders untouched) | ok |
