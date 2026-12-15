# Todo — LLM handoff export

Spec: `spec.md` (incl. accepted spec-review findings). Plain NUnit + Shouldly + NSubstitute tests in `UnitTests` (no Example Mapping).
Branch: `feature/llm-handoff-export`. Each task: code → build → tests green → `- [x]`.

## A. Repomix verification and options

- [ ] **1. Verify Repomix 1.8.0 `--config` behaviour** (spike, no production code).
  Check: `--config <json>` combines with `--output`/`--style` flags; `include` in the config behaves like `--include`; `instructionFilePath`, `removeEmptyLines`, `includeDiffs` keys work; glob metacharacters in a folder name need escaping. Record the findings (a few lines) at the end of `spec.md` §4.
  **Verification:** a measured note in `spec.md` §4; if `--config` does not merge as assumed, stop and report (spec change needed).
- [ ] **2. `RepomixOptions` + `RepomixResult` records** (`Handlers/RepomixOptions.cs`), `RepomixOptions.Lean`.
  **Verification:** build green.
- [ ] **3. `BuildRepomixArguments` (internal static) + `RepomixArgumentsTests`.**
  Default options → identical arguments to today; `Lean` flags; `ConfigFilePath` / `IncludeDiffs` / `InstructionFilePath` flags with forward slashes and quotes; never `--no-security-check`; npx command starts with `repomix `. Add `InternalsVisibleTo UnitTests` in `Handlers/Handlers.csproj`.
  **Verification:** `dotnet test UnitTests --filter RepomixArgumentsTests` green.
- [ ] **4. `ParseTotalTokens` (internal static) + `RepomixTokenParserTests`.**
  Strip ANSI, parse invariant, drop `,`/`.` separators; null/empty/missing → null. Cases: raw ANSI line → 429, `12,345` → 12345, `987`, no line, empty, null.
  **Verification:** `--filter RepomixTokenParserTests` green.
- [ ] **5. Wire `RepomixHandler.RunRepomixAsync`** to `RepomixOptions` + `RepomixResult?`; add `IRepomixRunner`, `RepomixHandler : IRepomixRunner`; update "update Repomix (`npm i -g repomix`)" hint on non-zero exit. Adapt the existing caller in `MainForm.MenuActions.cs` to the new result type (behaviour unchanged, token count shown).
  **Verification:** solution builds; existing Repomix-related tests unchanged in outcome (known red tests stay as listed in `CLAUDE.md`).

## B. Git

- [ ] **6. `IGitRunner` + `FakeGitRunner` + `GitRunner : IGitRunner`** with `GetRepoRootAsync(dir)`, `GetChangedFilesAsync(repoRoot, baseBranch)`, `BranchExistsAsync(repoRoot, name)` (skeleton, per-call `new GitRunner(dir)`, `-c core.quotepath=false`).
  **Verification:** solution builds.
- [ ] **7. Implement changed-file collection + `GitRunnerChangedFilesTests`** (temp `git init` repo).
  `base...HEAD` ∪ `diff HEAD` ∪ untracked, `--diff-filter=d`, directories (submodules) dropped, relative forward-slash paths, no duplicates. Cases: committed, uncommitted, untracked, deleted, duplicate, accented `é.cs`, on the base branch itself (only uncommitted).
  **Verification:** `--filter GitRunnerChangedFilesTests` green.

## C. Handoff pack builder

- [ ] **8. Embedded resources** `Handlers/Resources/handoff-instructions.md`, `overview-instructions.md` + `EmbeddedResource` entries in `Handlers.csproj`; loader helper.
  **Verification:** test: both resources load and are non-empty.
- [ ] **9. `HandoffPackBuilder.ResolveRepoRootAsync` + `FindActiveFeatureFolder`** + tests.
  Newest `.doc/YY-MM-DD *` by name; `26-12-15 b` beats `26-12-01 a`; folders without date prefix ignored; no `.doc` → null; not a git repo → error message via `IUserInterface`, null.
  **Verification:** `--filter HandoffPackBuilderTests` green.
- [ ] **10. `BuildAsync` (handoff pack)** + tests.
  Base branch `master` else `main`; include list = escaped feature glob + changed files → temp config JSON; instruction temp file = handoff text + user `~/.claude/CLAUDE.md` + project `CLAUDE.md` (missing skipped, `@` lines removed); options: `IncludeDiffs`, `RemoveEmptyLines` only, no compress; temp files deleted in `finally` also when Repomix fails; no feature folder → continues with warning; not a git repo → error, no Repomix call.
  **Verification:** tests assert on `RepomixOptions` received by the `IRepomixRunner` substitute and read the temp files inside its callback; green.
- [ ] **11. `BuildOverviewAsync`** + tests.
  `RepomixOptions.Lean`, target = repo root, no include list/config; instruction = overview text + project `CLAUDE.md` only; temp file deleted also on failure; not a git repo → error, no Repomix call.
  **Verification:** tests green.

## D. UI and docs

- [ ] **12. Menu items + handlers** (`MainForm.Designer.cs`, `MainForm.MenuActions.cs`): "Repomix Export (Lean)" (`_lean`), "LLM Handoff Pack" (`_handoff`, `FolderBrowserDialog` preselected with active feature folder), "LLM Project Overview" (`_overview`). "Select a folder first" warning as in the existing action; success message shows token count or "token count unknown"; handoff on base branch notes it.
  **Verification:** solution builds; full `dotnet test UnitTests/UnitTests.csproj` shows no new failures vs. the known red list.
- [ ] **13. Docs:** `.doc/USER_GUIDE.md` (three actions, secrets warning: check the pack before uploading), `ChangeLog.md`.
  **Verification:** both files updated; links/menu names match the UI.
- [ ] **14. Guided manual check (manual, with the user)** per `spec.md` §5: lean export, project overview, handoff pack on this branch; measure the share of the `CLAUDE.md` files in the pack (revisit if > ~10%). Claude prepares `manual-check.md`, output to a temp folder, then waits.
  **Verification:** `manual-check.md` outcome filled in; the token count appears in the message; the other-LLM questions answered as expected.
