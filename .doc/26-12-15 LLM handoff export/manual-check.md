# Manual check — LLM handoff export

What it proves (the unit tests cannot): the real Repomix process runs with the new flags, the token count shows up in the real dialogs, and the produced files have the right content.

Test data: none needed. All three actions only read the VecTool repo itself (this branch, `feature/llm-handoff-export`, with uncommitted changes); the output goes to `%TEMP%\vt-manual-check`.

Prepared by Claude: solution builds (Debug), Repomix 1.8.0 is in the npx cache.

## Steps (user)

0. Make the output folder and start the app:
   ```powershell
   New-Item -ItemType Directory -Force "$env:TEMP\vt-manual-check"
   ```
   ```powershell
   dotnet run --project OaiUI/Vectool.UI.csproj
   ```
1. In the app select the folder `C:\Git\vectool\Handlers` (the "select folder" control; one folder is enough).
2. **Plain export (for the size comparison):** `Actions` → `Export to Repomix`, save as `%TEMP%\vt-manual-check\plain.xml`.
   Expected: success dialog with `(~N tokens)`.
3. **Lean export:** `Actions` → `Repomix Export (Lean)`, save as `...\lean.xml`.
   Expected: success dialog with a token count lower than step 2; `lean.xml` smaller than `plain.xml`.
4. **Project overview:** `Actions` → `LLM Project Overview`, save as `...\overview.xml`.
   Expected: success dialog with a token count.
5. **Handoff pack:** `Actions` → `LLM Handoff Pack`. A folder dialog opens preselected on `.doc\26-12-15 LLM handoff export`: press OK. Save as `...\handoff.xml`.
   Expected: success dialog with a token count and the line "Check the pack for secrets before uploading it."
6. Close the app and tell me "ran".

Do not press: `Run Tests`, `Convert to MD`, anything that writes into the repo. Cancelling a dialog is fine (nothing is written).
If something else appears (an error dialog, "Repomix Not Found", a missing menu item): do not retry, copy nothing, tell me which step.

## Expected (Claude checks after "ran", by reading the files and logs)

- `lean.xml` smaller than `plain.xml`; its `.cs` files show signatures without method bodies.
- `overview.xml`: instruction header with the overview text and the project `CLAUDE.md`, no user `CLAUDE.md`; no `bin/`, `obj/`; `.cs` files compressed.
- `handoff.xml`: instruction header = handoff text, user `CLAUDE.md`, project `CLAUDE.md` in that order, no `@` lines; this feature folder's files; changed files in full (not compressed); a `git_diffs` section; share of the two `CLAUDE.md` files in the pack measured (revisit if > ~10%).
- Temp files `vt-pack-*` are gone from `%TEMP%`.

## Optional, other-LLM questions (user)

- Upload `overview.xml` to another LLM chat, ask "where is the Repomix process started?": it should name `RepomixHandler`.
- Upload `handoff.xml`, ask "what is the next unchecked task?": it should name task 14 (the guided manual check) in `todo.md`.

## Clean up (user)

- Restore: the actions add entries to the app's recent-files list (and the vector store selection in `%APPDATA%\VecTool\user-settings.json`); harmless, nothing to restore.
- Delete `%TEMP%\vt-manual-check` when done (only with your approval, I will not delete it).

## Outcome

Run 2026-12-15 (user ran the app; Claude read the files; a throwaway repro test `repro.xml` ran the real builder + Repomix).

| Check | Result |
|---|---|
| Lean smaller than plain, bodies elided | OK: 425,233 vs 532,073 bytes (-20%), 489 vs 1 elided-body markers |
| Overview: whole repo, compressed, overview text + project `CLAUDE.md`, no user `CLAUDE.md`, no `bin/obj` | OK (`overview2.xml`) |
| Handoff: header order handoff text, user, project `CLAUDE.md`; no `@` lines; feature folder; changed files in full (no elided bodies); `git_diffs`; only empty lines removed | OK (`handoff.xml`, `repro.xml`) |
| Temp files `vt-pack-*` removed | OK (0 left) |
| Token count in the success dialog | **Finding, fixed:** Repomix prints large counts with a no-break space (`48 084`), the parser read 48 (the repro returned 361 for a ~370k-token pack). `ParseTotalTokens` now joins digit groups across space / mojibake separators (ProcessRunner decodes with the console code page). 10 parser tests. Re-checked in the app after the fix: lean export shows `(~118 156 tokens)`. OK. |
| `CLAUDE.md` share of the handoff | instruction block 11 KB = ~5% of a pack without the stray 1.2 MB file; under the 10% limit, no change |
| Other-LLM questions | not run (optional) |

Notes:
- `handoff2.xml` was an overview run (header: compressed, "entire codebase"), not a handoff bug; the first `handoff.xml` was already correct. My first reading of `handoff.xml` was wrong: grep hits came from packs nested inside it.
- Packs saved inside the repo (`Handlers/overview.xml`, 1.2 MB, untracked) get packed into later packs, inflating them 5-10x. Not a code bug; the spec has no extra exclusions. Candidate follow-up: exclude `*.xml` outputs / the recent-files output folder, or warn.
- Untracked app artifacts (`%AppData%/VecTool/Generated/recentFiles.json` inside the repo) land in the handoff include list; same cause.
