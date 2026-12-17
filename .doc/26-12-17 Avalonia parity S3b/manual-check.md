# Manual check — Avalonia parity S3b

## What we test and why (plain words)

Two new things in VecTool Studio:

1.  **"Run Tests" remembers which solution file to test.** A solution file (`.sln` or `.slnx`) tells `dotnet` which projects belong together. If there is exactly one in your folder, Studio just uses it. If there are none or several, Studio asks you to pick one, and then **remembers your pick** so it does not ask again.
2.  **"Included files" filter.** You can say "only export files named `*.cs`". Everything else is left out of the exports.

We check them in the real app because the automated tests cannot click buttons.

## What I prepared (you do not need to do this)

All of it lives in `%APPDATA%\VecTool\Generated\vt-manual-check\`:

*   `s3b-check\` : a tiny test project with one solution file `A.slnx`, one code file `Demo\UnitTest1.cs`, a text file `Demo\Notes.txt` and `README.md`.
*   `s3b-spare\B.sln` : a second solution file. You will copy it next to `A.slnx` in step 3, so there are two to choose from.
*   `vectorStoreFolders.json.bak-s3b` : a backup of your profiles, just in case.

## Important: start from a clean profile

Last time the old profile `vt-s3-check` was used. It already remembers `A.slnx`, so it would hide what we want to see. **Do not use it.** Make a new profile in step 1.

## Steps

Start Studio (skip if it is already open):

```
dotnet run --project C:\Git\vectool\VecTool.Studio\VecTool.Studio.csproj
```

For every step: if you see something different from "You should see", stop and tell me the step number and what you saw.

**Step 1 — Make a new profile.**  
Main tab: create a new vector store profile named `vt-s3b-check`. Add exactly one folder to it: `%APPDATA%\VecTool\Generated\vt-manual-check\s3b-check` (the folder that contains `A.slnx`). Add no other folder.  
You should see: the profile with that one folder.  
\-- NB: Selected folders show absolute path, not "`%APPDATA%\VecTool\Generated\vt-manual-check\s3b-check`"

**Step 2 — Run Tests with one solution file.**  
Press Run Tests (Ctrl+T).  
\-- NB: shortcuts are not working  
  
You should see: **no** "pick a file" window (there is only one solution file, so Studio just takes it). Only the "Save test results as..." window. Save the result anywhere.  
\-- ok  
Then open the Settings tab: the line "Test solution" says `(none)`. That is right: with one file there is nothing to remember. -- OK

**Step 3 — Add a second solution file, Run Tests again.**  
Copy `B.sln` next to `A.slnx` (paste this in PowerShell):

```
Copy-Item "$env:APPDATA\VecTool\Generated\vt-manual-check\s3b-spare\B.sln" "$env:APPDATA\VecTool\Generated\vt-manual-check\s3b-check\B.sln"
```

Press Run Tests.  
You should see: a "Select Solution File" window (two files now, Studio cannot guess). Pick `B.sln`, then save the result. -- ok  
Then open the Settings tab: "Test solution" shows the path of `B.sln`.  
\-- ok NB: the path is too long to see the end. a tooltip over path labels would help.  
\-- tooltip for export menu items needs to shortly explain what they are doing.

**Step 4 — Studio remembers, and Clear forgets.**  
Press Run Tests again.  
You should see: **no** pick window (Studio remembered `B.sln`), only the Save window.  
Now Settings tab, press **Clear** next to "Test solution": the line becomes `(none)`. Press Run Tests once more: the pick window is back. Press Cancel in it (nothing should run). --ok

**Step 5 — Turn on the filter.**  
Settings tab: in the box "Included files" type `*.cs` (one line) and press **Save**.  
You should see: the line above the table says `Only: *.cs`.

**Step 6 — Filter in Convert to Markdown.**  
Press Convert to Markdown, save into `%APPDATA%\VecTool\Generated\vt-manual-check\out`. -- this folder is missing  
You should see: the result file mentions only `Demo\UnitTest1.cs`. No `README.md`, no `Notes.txt`, no `.csproj`.

**Step 7 — Filter in Repomix.**  
Press Export to Repomix (Ctrl+R), save it in the same `out` folder.  
You should see: only `.cs` files inside. If a warning "Include list not fully applied" pops up, tell me.

Do not press: Git Changes, LLM Handoff (not part of this check).

## What I check afterwards (you do nothing)

*   `%APPDATA%\VecTool\vectorStoreFolders.json`: profile `vt-s3b-check` has `IncludedFiles = ["*.cs"]` and `TestSolution = null` (cleared in step 4).
*   The log in `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`: a line `Repomix --include: 1 globs`.
*   The result files of steps 2, 3, 4, 6, 7.

## Clean up (only with your OK)

Delete the profile `vt-s3b-check` in the app, and the folders `s3b-check`, `s3b-spare` and `out` under `vt-manual-check`. The old profile `vt-s3-check` still remembers `A.slnx`; press Clear in its Settings tab if you do not want that.

## Outcome

Run 1 (user): not conclusive. The wrong profile (`vt-s3-check`) was used, so the pick window and the "remembered" behaviour were correct but did not match the old steps. No code bug found. Steps 5-7 not run.  
Run 2 (user ran, Claude checked the logs and files, profile used: `vt-s3-check` with the single folder `s3b-check`):
- Include filter OK: Markdown export lists 4 `.cs` files, `README.md`, `Notes.txt`, `.csproj`, `.dll` and so on are logged as "not in include list"; Repomix got `--include: 1 globs`, output 4 `.cs` files. The 3 extra `.cs` files are `Demo\obj\...` (generated by my prep `dotnet test`, no `.gitignore` in the test folder): test data issue, not a bug.
- Run Tests: one run on `A.slnx` (10:17), one pick saved and run on `B.sln` (10:24). Matches steps 2 and 3.
- Not proven: step 4 (remembered `B.sln` used without picker; Clear). No third `dotnet test` run in the log, and the profile still holds `TestSolution = ...\B.sln`, so Clear either was not pressed or did not work. Open question to the user.

Run 3 (user): step 4 re-check passed (two solution files in the folder, Clear done, Run Tests opens the picker). Manual check CLOSED, all steps proven.
Why the old profile came back: two Studio instances ran at the same time (started 10:04 and 10:11, exits 10:34 and 10:43). The 10:04 instance still held the old profile list in memory; its Clear at 10:39:09 saved that whole list and overwrote the new profile (folders and include list lost). Not an S3b bug; backlog item added (no single-instance guard, last writer wins).
