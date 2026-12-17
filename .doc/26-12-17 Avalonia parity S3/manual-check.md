# Manual check — Avalonia parity S3a (layered exclusions)

Proves what tests cannot: the migration of the real `vectorStoreFolders.json`, preset seeding in `%APPDATA%`, the Settings tab in the real window, and that MD and Repomix exports both drop excluded folders.

## Prepared (by Claude)

*   Build: `dotnet build VecTool.sln` ok (Debug). Studio is not running.
*   Test project (created via terminal, real files): `%APPDATA%\VecTool\Generated\vt-manual-check\s3-check\` with `App.csproj`, `obj\x.txt`, `docs-old\y.md`, `src\a.cs`.
*   Output folder for exports: pick `%APPDATA%\VecTool\Generated\vt-manual-check\` in the save dialogs.
*   **Waiting for your approval:** a backup copy of `%APPDATA%\VecTool\vectorStoreFolders.json` as `vectorStoreFolders.json.bak-s3-manual` (the app makes its own `.bak-<time>` on migration, this one is the extra safety net).
*   State to restore afterwards: `vectorStoreFolders.json` (migrated), `%APPDATA%\VecTool\presets\` (new), profile `vt-s3-check` (you create it).
*   Logs: `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`.

## Steps

Start: `dotnet run --project VecTool.Studio/VecTool.Studio.csproj`

1.  **Migration and presets (no clicks).** After the window appears, close it. In `%APPDATA%\VecTool\` expect: `vectorStoreFolders.json.bak-<date>-<time>` and a `presets\` folder with `dotnet.json`, `kotlin.json`, `flutter.json`, `node.json`, `python.json`. Start the app again.
2.  **Create the test profile.** Main tab: type `vt-s3-check` in "New vector store name", **Create**, then **Select Folders...** and pick the `s3-check` folder.
3.  **Settings tab.** Open it. Expected: heading shows `vt-s3-check`; the `dotnet` row says "suggested" (not ticked); preview shows only global entries (`.git`, `Logs`, ... `*.log`).
4.  **Edit and save.** Tick `dotnet`, type `docs-old` in "Extra folders", press **Save**. Expected: preview shows `obj` from `preset: dotnet` and `docs-old` from `profile`; "unsaved changes" disappears.
5.  **MD export.** Actions > Convert to MD, save under `vt-manual-check`. Expected: the file contains `src/a.cs`, and neither `obj/x.txt` nor `docs-old/y.md`.
6.  **Repomix export.** Actions > Export to Repomix, same folder. Expected: same content rule (`src/a.cs` in, the other two out).
7.  **.vtignore.** Settings tab, project folder row: **Open .vtignore**. Expected: a question "Create .vtignore in ...?"; press **No** first (nothing created), then again and **Yes** (file created and opened with a comment header).
8.  **Existing profiles.** Open one of your old profiles in the Main tab, then the Settings tab. Expected: the extras hold only entries that were not global (no `obj`, `bin`, `.git`...), no preset ticked.

Do not press: **Remove** on real profiles.

## Restore (after the check)

Remove the test profile in the Main tab (**Remove** on `vt-s3-check`). The migrated `vectorStoreFolders.json` is the new normal; to go back to the old file: copy the `.bak-s3-manual` over it. Test data and `presets\` are deleted only with your approval.

## Outcome

Run 1 (2026-12-17, user ran it; Claude read files and log):

1.  Migration and presets: **ok.** `vectorStoreFolders.json.bak-20261217-072610` (5621 bytes, written by the app, log `Backed up the profile file`, `Migrated ... to schema 2`), `presets\` holds `dotnet, flutter, kotlin, node, python`. Every profile has `SchemaVersion` 2.
2. Profile `vt-s3-check`: **ok** (exists, folder `s3-check`).
4. Save: **ok.** Stored as `presets=dotnet`, extras `docs-old`.
5. MD export: **ok.** `vt-s3-check_unknown_codebase.md` contains `a.cs`, not `x.txt` / `y.md`. Log: legacy matcher ignored `obj` and `docs-old`.
6. Repomix: **ok.** Log: `Repomix --ignore: 24 globs, 301 chars`, args hold `**/obj/**` and `**/docs-old/**`; `vt-s3-check_unknown_repomix.xml` contains `a.cs`, not `x.txt` / `y.md`.
7. `.vtignore`: **ok.** Two questions in the log; the file exists with the two comment lines only (created after Yes; No before it created nothing).
8. Old profiles: extras are not empty, as designed: entries that were not in the trimmed global list (`.dart_tool, ephemeral, x64, x86, packages, obj, bin, build, .gradle`, `*.vsidx, *.testlog, *.`) stay as extras, so exports exclude nothing less than before. Ticking the matching preset and saving drops the duplicates. `VecTool` has `dotnet` ticked, no extras.

Visual items (user, 2026-12-17): "suggested" badge on `dotnet` **ok**; "unsaved changes" label appears and disappears on Save **ok**; preview source column (`preset: dotnet` / `profile`) **not looked at** (user did not notice it in step 4). Logic is covered by the `ExclusionSettings.EffectivePreview` scenarios; the DataGrid column binds `SourceDisplay`. Accepted as unverified visually.

Findings:

*   **F1 (low, pre-existing, not this feature):** the MD export logs two `[ERROR]` lines (`No ignore patterns found in .gitignore or .vtignore`, `Failed to load patterns ... matcher will not be used`) for a folder without `.gitignore`/`.vtignore`, then falls back to the legacy list (which does the right thing). Noise, no wrong output; the spec's "no ERROR for presets" holds (no preset error). Candidate for the backlog.

## Run 2 — preview sort and filter (H1)

Prepared: cleanup of run 1 done by Claude (user approved): `s3-check` folder and both exports deleted. The `vt-s3-check` profile is still in the profile list (remove it on the Main tab). Studio must be closed and rebuilt first (`dotnet build VecTool.sln`; the running Studio locks the DLLs).

1.  Settings tab, pick a profile with a preset ticked. Click the **Pattern**, **Kind**, **Source** headers: rows sort ascending, second click descending.
2.  Type `pre` in the filter box: only rows from a preset remain; the line next to the box says "N of M entries". Clear it with the x: all rows are back.
3.  With the filter active, tick/untick a preset: the preview recalculates and stays filtered.

Outcome (user, 2026-12-17): sorting by header and the filter **work** (user report; the filter-while-toggling step 3 was not reported separately).
