# Manual check — Recent Files size and multi-row remove

Test data: `%APPDATA%\\VecTool\\Generated\\vt-manual-check\\src` (`Alpha.cs`, `notes.md`). Outputs go to `...\\vt-manual-check`.
State backup: `...\\vt-manual-check\\backup` (`recentFiles.json`, `vectorStoreFolders.json`, `user-settings.json`).

## Steps

1. Start the app: `dotnet run --project C:\\Git\\vectool\\VecTool.Studio\\VecTool.Studio.csproj`
2. Tab "Main": type `vt-manual-check` as the new vector store name, "Create", then "Select Folders..." and pick the `src` folder.
3. Menu Actions, "Convert to MD": save as `check1.md` in `vt-manual-check`. Run it again and save as `check2.md`.
4. Tab "Recent Files": both entries show a non-zero Size; compare with the file size in Explorer (right-click, "Show in Explorer").
- User noted: check 2 has double size and doubled content. Not a bug, see Outcome.
5. Select only `check1.md` and `check2.md` (Ctrl+click), right-click, "Remove from recent list".
6. Close the app.

## Expected

* Size is not 0 and equals the file on disk. - OK
* Both rows disappear together; other entries stay; the two `.md` files remain on disk. - OK

## Clean up

Remove the `vt-manual-check` vector store ("Remove" on the Main tab). The test folder is deleted only after approval.

## Outcome

Run 2026-12-17 (user), logs and files read by Claude. **Passed.**

- **Size:** `recentFiles.json` has `fileSizeBytes: 30164` for `vt-manual-check1_unknown_codebase.md`; the file on disk is 30164 bytes. Equal.
- **Multi-row remove:** the log shows four `RemoveRecentFile` entries within 36 ms (02:09:43, the four `WhyThatMove_*_repomix.xml` rows), then one list refresh; the files stay on disk. A single-row remove (02:14:23, `check2`) also works (fallback to `SelectedItem`).
- **Deviation from the steps:** the profile had three source folders, among them the whole `Generated` folder, not only `src`. So the second export (9 files, 2144 LOC; disk size 61077 bytes) included the first export's output: that is the doubled content, not a defect of this fix. The files were saved under the app's suggested names (`vt-manual-check1/2_unknown_codebase.md`), not `check1/2.md`.
- **Seen, out of scope:** `No ignore patterns found` is logged as ERROR for the `Generated` folder (already in the backlog).
- Not checked: the size shown in the Recent Files "Size" column in the UI (only the stored value).

