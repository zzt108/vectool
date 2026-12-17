# Manual check — Recent Files bundle

Proves what tests cannot: real `DataGrid` widths, the Windows "Choose an app" dialog, a real unreachable share.

## Prepared (by Claude)

*   Build: `dotnet build VecTool.sln` ok (Debug). Studio was not running.
*   Backup of the list: `%APPDATA%\VecTool\Generated\recentFiles.json.bak-bundle-check`.
*   Two entries added to the live `recentFiles.json` (59 entries now):
    *   `%APPDATA%\VecTool\Generated\vt-manual-check\with space\open with test.md` (real file, path with a space)
    *   `\\vt-nonexistent\share\x.md` (fake UNC, never reachable)
*   `%APPDATA%\VecTool\uiState.json` does not exist yet: widths start at the defaults.
*   Logs: `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`.

## Steps

Start: `dotnet run --project VecTool.Studio/VecTool.Studio.csproj`

1.  **Widths.** Recent Files tab: drag the `Type` and `Size` column borders to clearly different widths. Close the window (X). Start the app again. Expected: `Type` and `Size` keep their widths, `File` still fills the rest.  
    \- ok
2.  **Open with.** Find `open with test.md`, right-click, **Open with...**. Expected: the Windows "Choose an app" dialog for that file. Cancel it. (Decides quoted vs unquoted path; if the dialog says the file cannot be found, tell me.) Also: right-click the grey/UNC row: **Open with...** must be as for **Open file in default app** (enabled while the row is still shown as present).  
    \- no dialog appears at all
3.  **Unreachable share.** Click **Refresh**. Expected: the window stays responsive (scroll, type in the filter) while the `x.md` row is first normal, then turns grey after the share timeout (seconds). Do not click **Open file** on that row (that check runs on the UI thread by design).  
    \- refresh doesnt seem to do anything. x.md stays grey italic, no change
4.  **Drag.** Drag `open with test.md` into Explorer. Expected: the file is copied, no error.  
    \- ok

Do not press: **Remove from recent list** on real rows.

## Restore (after the check)

Put the backup back: `Copy-Item 'C:\Users\zzt\AppData\Roaming\VecTool\Generated\recentFiles.json.bak-bundle-check' 'C:\Users\zzt\AppData\Roaming\VecTool\Generated\recentFiles.json' -Force`. `uiState.json` and `vt-manual-check` are deleted only with your approval.

## Outcome

Run 1 (2026-12-17, user):

1.  Widths: **ok**.
2.  Open with: **finding.** No dialog. Log shows `rundll32.exe` was started (`Opened '...' with a chosen app`, 4 times), so the quoted path `OpenAs_RunDLL "path"` is swallowed silently. Fix: unquoted path (the spec fallback). Needs a re-run of this step.
3.  Unreachable share: **ok, with a caveat.** `x.md` was grey and stayed grey; no warning in the log. A non-existent host fails fast, so the row turns grey within moments of start, not after a long timeout. The responsiveness half of the check could not be seen with this fast-failing host (a real slow share would show it).
4.  Drag: **ok**.

Run 2 (user): step 2 after the unquoted fix: **ok**, the dialog appears. All four steps passed.

Cleaned up (user approved): `recentFiles.json` restored from the backup, `vt-manual-check\with space` and `uiState.json` deleted. The backup file `recentFiles.json.bak-bundle-check` is kept.

## Run 3 — widths across tab switches (task 20, review F1/F2)

Prepared: `dotnet build` ok, `uiState.json` does not exist (defaults), Studio not started by Claude.

Start: `dotnet run --project VecTool.Studio/VecTool.Studio.csproj`

1.  Recent Files tab: drag the `Type` and `Size` borders to clearly different widths. Switch to the **Main** tab and back. Expected: the widths are unchanged.
2.  Resize `Type` and `Size` again (different from step 1). Switch to **Main**, then close the window (X) while on Main. Start the app again. Expected: the widths from step 2 are restored.

Outcome (user): both steps **ok**. `uiState.json` holds the last widths (`Type` 130, `Size` 90, `Generated` 217, `Project` 532); no warning in the log.

Cleanup: `uiState.json` can be deleted if you want the defaults back (kept until you say).
