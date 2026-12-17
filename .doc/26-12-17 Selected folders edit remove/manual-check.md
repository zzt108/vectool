# Manual check — Selected folders edit/remove

Proves what the ViewModel tests cannot: bindings, button enablement, the real folder picker, persistence.

## Test data

Base folder (the app's Generated folder, not `%TEMP%`): `C:\Users\zzt\AppData\Roaming\VecTool\Generated\vt-manual-check\`

| Folder | Use |
|---|---|
| `a`, `b`, `c` | Selected folders of the new profile |
| `d` | replacement for `b` |
| `w1` | the one Watched folder |
| `w2` | replacement for `w1` |

The profile `manual-check-folders` is created by you in the app; no existing profile is touched. `vectorStoreFolders.json` and `user-settings.json` are not edited by hand.

## Steps

Build is green (`dotnet build VecTool.sln`). Studio was not running when prepared.

1. Start the app:
   ```powershell
   dotnet run --project VecTool.Studio/VecTool.Studio.csproj
   ```
2. Main tab: type `manual-check-folders` in the new-profile box, create it, make sure it is selected.
3. **Select Folders...** three times: pick `a`, then `b`, then `c`. The list shows `a, b, c`.
4. Check enablement: with nothing selected **Edit Folder...** and **Remove Folder** are greyed out. Click `b`: both turn on.
5. **Edit Folder...**: the picker opens at `b`. Pick `d`. Expected: list `a, d, c`, `d` stays selected.
6. Select `a`, **Remove Folder**. Expected: list `d, c`, no confirm dialog, nothing selected, both buttons greyed out.
7. **Add Watched Folder...**: pick `w1`. Select it, **Edit Watched Folder...**: the picker opens at `w1`. Pick `w2`. Expected: list shows only `w2`.
8. Missing folder: in Explorer delete the folder `c` (inside `vt-manual-check`). Select `c` in the app, **Edit Folder...**. Expected: the picker opens (without a start location, no crash). Cancel it. Expected: list unchanged.
9. Do not press: **Remove Profile** on any other profile.
10. Close the app, start it again (step 1), select `manual-check-folders`. Expected: Selected folders `d, c`, Watched folders `w2`.

If something else appears (error dialog, crash, buttons that stay grey): stop, tell me what you saw.

## Expected result

- `%APPDATA%\VecTool\vectorStoreFolders.json`, profile `manual-check-folders`: `FolderPaths` = `[...\d, ...\c]`, `WatchedFolders` = `[...\w2]`.
- No ERROR line in `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`.

## Outcome

Ran 2026-12-17 with the user. **Passed.**

- `vectorStoreFolders.json`, `manual-check-folders`: `FolderPaths` = `[...\d, ...\c]`, `WatchedFolders` = `[%APPDATA%\VecTool\Generated\vt-manual-check\w2]` (stored with the variable, as designed).
- Log: `cmd=EditFolder` (02:58:09), `cmd=RemoveFolder` (02:58:23), `cmd=EditWatchedFolder` (02:59:27) each saved once. No ERROR after the check started; the three ERROR lines in the log are from 02:06 (`ConvertToMarkdown`, "No ignore patterns found", already in the backlog) and predate this check.
- Missing-folder picker and restart persistence: confirmed by the user ("manual check done"), no error in the log.

## Clean up

- In the app: select `manual-check-folders`, **Remove Profile**.
- Delete `C:\Users\zzt\AppData\Roaming\VecTool\Generated\vt-manual-check\` only with your approval.
