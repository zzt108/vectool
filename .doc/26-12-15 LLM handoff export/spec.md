# Spec — LLM handoff export

## 1. Context & Goal

VecTool becomes a fallback for Claude Code: when Claude Code is unavailable, the user feeds another LLM chat (ChatGPT, Gemini, ...) a single file. Token use must be minimal.

Three deliverables, in this order:

1. **Lean Repomix export.** A new menu action next to the existing Repomix export. Same flow, plus `--compress --remove-comments --remove-empty-lines`. `--compress` uses Tree-sitter to keep signatures and structure and drop method bodies.
2. **Handoff pack.** One Repomix file with only what another LLM needs to continue the active feature:
   - an instruction header, passed via `--instruction-file-path`: fixed handoff text + the **user** `~/.claude/CLAUDE.md` + the **project** `CLAUDE.md` (each only if it exists; `@import` lines removed). Both files are outside the include list (user file is outside the repo, project file is gitignored), so the instruction file is the only way in. The workflow (6 phases) may live in either file. Skills are not included (a skill is a Claude Code mechanism; what the other LLM needs is in the `CLAUDE.md` files);
   - the active feature folder `.doc/<YY-MM-DD name>/` (spec, todo, review ...);
   - the files changed on the branch against the base branch, plus uncommitted changes, with **full content** (not compressed, because these are the files the LLM has to edit);
   - the uncommitted diff (`--include-diffs`);
   - `--remove-empty-lines` only;
   - the include list, instruction path and flags go into a temp Repomix `--config` JSON file (no command-line length limit, no comma problem).

3. **Project overview.** Whole repository (repo root, not the selected folders), compressed like the lean export, for general questions about the project to another LLM chat. Instruction header: fixed overview text ("answer from this code; it is a signature-level compressed view, method bodies are omitted") + the **project** `CLAUDE.md` only (the user `CLAUDE.md` is about how to work with the user, not needed for Q&A). No extra exclusions: `.gitignore` and Repomix defaults only; the token count in the message shows whether to narrow it.

All three actions show the token count reported by Repomix in the success message.

Language support of `--compress` (measured, Repomix 1.8.0): TypeScript, JavaScript, Java, C# are compressed to signatures; **Kotlin is not** (files stay whole; only comments and empty lines are removed). Other languages untested. Compression is lossy: good for questions, not for editing (hence the handoff pack carries changed files in full).

Out of scope: mapping `VectorStoreConfig` exclusions to Repomix `--ignore` (existing TODO), clipboard copy, the committed branch diff as a diff (the changed files are included in full instead), the OpenAI vector store upload.

## 2. Affected Files

Modify:
- `Handlers/RepomixHandler.cs` — `RepomixOptions` parameter, argument building, token-count parsing, return a result with path + token count.
- `Core/Abstractions/IGitRunner.cs` — `GetRepoRootAsync(dir)`, `GetChangedFilesAsync(repoRoot, baseBranch)`, `BranchExistsAsync(repoRoot, name)`.
- `Core/GitRunner/GitRunner.Core.cs`, `GitRunner.Commands.cs` — `GitRunner : IGitRunner` (today it does not implement it); new methods create `new GitRunner(dir)` per call like the existing overload; git runs with `-c core.quotepath=false`.
- `UnitTests/Fakes/FakeGitRunner.cs` — new interface methods.
- `Handlers/Handlers.csproj` — `EmbeddedResource` for `Resources/handoff-instructions.md`, `InternalsVisibleTo UnitTests`.
- `OaiUI/MainForm/MainForm.MenuActions.cs` — two new menu handlers; existing Repomix handler adapted to the new result type.
- `OaiUI/MainForm/MainForm.Designer.cs` — three menu items: "Repomix Export (Lean)", "LLM Handoff Pack", "LLM Project Overview".
- `.doc/USER_GUIDE.md`, `ChangeLog.md`.

Create:
- `Handlers/RepomixOptions.cs` — options record.
- `Handlers/HandoffResources.cs` — loader of the embedded instruction texts; `UnitTests/Handlers/HandoffResourcesTests.cs`.
- `OaiUI/MainForm/MainForm.Core.cs` — event wiring of the three new menu items.
- `Handlers/IRepomixRunner.cs` — seam used by `HandoffPackBuilder`; `RepomixHandler : IRepomixRunner`.
- `Handlers/HandoffPackBuilder.cs` — collects the inputs and calls `RepomixHandler`.
- `Handlers/Resources/handoff-instructions.md`, `Handlers/Resources/overview-instructions.md` — fixed instruction texts (embedded resources).
- `UnitTests/Handlers/RepomixArgumentsTests.cs`, `UnitTests/Handlers/RepomixTokenParserTests.cs`, `UnitTests/Handlers/HandoffPackBuilderTests.cs`, `UnitTests/Core/GitRunnerChangedFilesTests.cs` (temp `git init` repo).

## 3. Architecture & Data Flow

```csharp
public sealed record RepomixOptions(
    bool Compress = false, bool RemoveComments = false, bool RemoveEmptyLines = false,
    IReadOnlyList<string>? Include = null, bool IncludeDiffs = false,
    string? InstructionFilePath = null, string? ConfigFilePath = null)
{ public static RepomixOptions Lean => new(true, true, true); }

public sealed record RepomixResult(string OutputPath, int? TotalTokens);

// RepomixHandler
Task<RepomixResult?> RunRepomixAsync(string targetDirectory, string outputPath,
    VectorStoreConfig? config = null, RepomixOptions? options = null, CancellationToken ct = default);
internal static string BuildRepomixArguments(string target, string output, string command, RepomixOptions options);
internal static int? ParseTotalTokens(string stdout);

// HandoffPackBuilder (ctor: IRepomixRunner, IGitRunner, IUserInterface)
Task<string?> ResolveRepoRootAsync(string anyFolderInRepo, CancellationToken ct); // null + error message if not a git repo
string? FindActiveFeatureFolder(string repoRoot);            // newest ".doc/YY-MM-DD *" by name
Task<RepomixResult?> BuildAsync(string repoRoot, string featureFolder, string outputPath, CancellationToken ct);
Task<RepomixResult?> BuildOverviewAsync(string repoRoot, string outputPath, CancellationToken ct);  // whole repo
```

- **Base branch:** `master` if it exists, otherwise `main`.
- **Changed files** (in `GitRunner.GetChangedFilesAsync`): `git diff --name-only --diff-filter=d <base>...HEAD` ∪ `git diff --name-only --diff-filter=d HEAD` ∪ untracked (`git ls-files --others --exclude-standard`), all with `-c core.quotepath=false`; directory entries (submodules) dropped; paths relative to the repo root, forward slashes; duplicates once.
- **Include list:** `.doc/<feature>/**` + changed files (literal paths, no glob escaping, see §4), as a JSON array in the temp config file.
- **Instruction file:** a temp file = embedded `handoff-instructions.md` + `~/.claude/CLAUDE.md` + project `CLAUDE.md` (each if it exists, lines starting with `@` removed). The temp instruction and config files are deleted in `finally`.
- **Overview:** `BuildOverviewAsync` runs `RepomixOptions.Lean` on `repoRoot` with no include list; its temp instruction file = embedded `overview-instructions.md` + project `CLAUDE.md` (if it exists, `@` lines removed); no config file needed (no include list), deleted in `finally`. The UI entry is the same as for the handoff (`ResolveRepoRootAsync(selectedFolders.First())`, then `SaveFileDialog`, default name suffix `_overview`), without the feature folder dialog.
- **Entry point in the UI:** `MainForm` calls `ResolveRepoRootAsync(selectedFolders.First())` (same "select a folder first" warning as the existing action), then `FindActiveFeatureFolder`, then the dialogs. Default output name via `RecentFilesOutputManager.BuildOutputPath` with suffix `_handoff` (lean export: `_lean`), `SaveFileDialog` as in the existing action.
- **Feature folder in the UI:** `FolderBrowserDialog` preselected with `FindActiveFeatureFolder`, the user confirms or changes it.
- **SOLID:** `RepomixHandler` stays the only Repomix process wrapper (SRP); `HandoffPackBuilder` only collects inputs. Argument building and token parsing are pure static functions, so they are unit-testable without a process. Git access goes through `IGitRunner` (DIP, mockable with NSubstitute).
- `InternalsVisibleTo("UnitTests")` is added to `Handlers` if it is missing.

## 4. Edge Cases & Risks

- **Repomix version:** tested with 1.8.0 (all used flags exist there). A non-zero exit already shows stderr; the message adds "update Repomix (`npm i -g repomix`)".
- **Token count:** Repomix stdout contains ANSI colour codes (measured on 1.8.0: `ESC[37m Total Tokens:ESC[39m ESC[37m429ESC[39m tokens`). `ParseTotalTokens` strips ANSI first. Missing line → `null`, message says "token count unknown"; never fails the export.
- **Culture:** token counts may have thousands separators (`12,345`); parse invariant, strip `,` and `.` separators; Repomix prints a no-break space as separator for large counts (and ProcessRunner may deliver it as mojibake), so digit groups are also joined across 1-3 space/non-ASCII characters (measured in the manual check).
- **Not a git repo / git missing:** the handoff action shows an error and stops; the lean export does not need git.
- **No feature folder:** the dialog opens at `.doc/`; an empty `.doc` or no `.doc` → handoff continues without feature docs, with a warning in the message.
- **No changed files:** the pack holds only instructions + feature docs; allowed. **Nothing at all** (no feature folder and no changed files): empty `include` means "everything" to Repomix, so the builder warns and does not run.
- **Output inside the repo:** a saved pack is picked up by the next pack; the builder warns when the output path is inside the repo (no exclusion).
- **Long include list / commas / spaces:** solved by the `--config` file. Include entries are passed as **literal paths, not escaped** (see the measured note below).
- **Measured on Repomix 1.8.0 (task 1 spike, temp fixture repo):**
  - `--config <json>` combines with `--style` and `--output` flags; `include`, `output.instructionFilePath`, `output.removeEmptyLines` and `output.git.includeDiffs` all take effect (instruction text and `<git_diffs>` present in the output, only the listed files packed).
  - `include` in the config matches the same as the `--include` flag.
  - Literal paths work for spaces, `[ ]`, `( )`, `+`, `!`, `#`, `'` and non-ASCII names. **Escaping breaks them** (`\[wip\]`, `[[]wip[]]` match nothing), so the spec's earlier "escape glob metacharacters" is dropped.
  - Names containing `{...,...}` (brace expansion) match nothing, escaped or not. Known limitation: such a feature folder or changed file is missing from the pack; `HandoffPackBuilder` warns in the message when an include entry contains `{`.
- **On the base branch itself:** `master...HEAD` is empty, only uncommitted and untracked files appear; allowed, noted in the message.
- **Temp files:** instruction and config files always deleted in `finally`, also when Repomix fails.
- **Missing `CLAUDE.md` files:** not an error; the pack is built from what exists.
- **Secrets:** handoff includes untracked files; `.env`-style files are excluded only if gitignored. Repomix's own security check is on by default and the handler never passes `--no-security-check`. The USER_GUIDE still warns to check the pack before uploading.
- **Overview size:** a large repo can still exceed a chat's context window; the message shows the token count and the user narrows the folders (selected-folder lean export) if needed. Kotlin files stay uncompressed (see §1).
- **Token cost of the instruction header:** user + project `CLAUDE.md` are included whole; the manual check measures their share of the pack.

## 5. Verification Strategy — Rules & Examples

Example Mapping: **not used** (`VecTool.Specs` does not exist yet). Plain NUnit + Shouldly + NSubstitute tests in `UnitTests`.

Unit tests:
- `RepomixArgumentsTests`
  - default options → same arguments as today (`--style xml --output "..." "..."`), regression guard;
  - `Lean` → contains `--compress`, `--remove-comments`, `--remove-empty-lines`;
  - `ConfigFilePath`, `IncludeDiffs`, `InstructionFilePath` → the flags, path with forward slashes and quotes;
  - arguments never contain `--no-security-check`;
  - npx command → starts with `repomix `.
- `RepomixTokenParserTests`: raw line `"\u001b[37m Total Tokens:\u001b[39m \u001b[37m429\u001b[39m tokens"` → 429; `"Total Tokens: 12,345 tokens"` → 12345; `"Total Tokens: 987"` → 987; no such line → null; empty / null → null.
- `GitRunnerChangedFilesTests` (temp `git init` repo): committed, uncommitted, untracked, deleted, duplicate and accented file name (`é.cs`); on the base branch itself only uncommitted files.
- `HandoffPackBuilderTests` (temp directory + NSubstitute `IGitRunner` and `IRepomixRunner`; assert on the `RepomixOptions` received and read the temp files inside the substitute's callback):
  - `FindActiveFeatureFolder` picks `26-12-15 b` over `26-12-01 a`; ignores folders without a date prefix; no `.doc` → null;
  - include list = feature glob + changed files; written to the config file;
  - instruction file contains the handoff text, user and project `CLAUDE.md` in that order, no `@` lines; a missing file is skipped; temp files deleted after the run, also when Repomix fails;
  - embedded `handoff-instructions.md` and `overview-instructions.md` load and are non-empty;
  - `BuildOverviewAsync`: options = `Lean`, no include list, target = repo root; instruction file = overview text + project `CLAUDE.md` only (no user `CLAUDE.md`); temp file deleted also when Repomix fails; no git repo → error message, no Repomix call;
  - no git repo → error message, no Repomix call.

Manual check (with the user): run both actions on a copy-free target (VecTool repo itself, read-only operation; output to a temp folder).
- Lean export: success message shows a token count; the file is smaller than a normal Repomix export of the same folder.
- Project overview on the VecTool repo: success message shows a token count; the file holds signatures (no method bodies in `.cs` files), the project `CLAUDE.md` in the header, and no `bin/`/`obj/`. Ask another LLM chat "where is the Repomix process started?"; it names `RepomixHandler`.
- Handoff pack on this feature's branch: the file contains the instruction header with user and project `CLAUDE.md`, this feature folder, the changed files in full; token count shown. Upload it to one other LLM chat and ask "what is the next unchecked task?"; it answers with the right `todo.md` item.

## 6. Diagrams

```plantuml
@startuml
title Handoff pack — main flow
actor User
participant MainForm
participant HandoffPackBuilder as HPB
participant IGitRunner as Git
participant "IRepomixRunner\n(RepomixHandler)" as RH

User -> MainForm : LLM Handoff Pack
MainForm -> HPB : ResolveRepoRootAsync(selected folder)
MainForm -> HPB : FindActiveFeatureFolder(repoRoot)
MainForm -> User : confirm feature folder + output path
MainForm -> HPB : BuildAsync(repoRoot, feature, output)
HPB -> Git : BranchExistsAsync / GetChangedFilesAsync(base)
HPB -> HPB : write temp instruction file\n(handoff text + user + project CLAUDE.md)\nand temp config (include list)
HPB -> RH : RunRepomixAsync(root, output,\nConfigFilePath, IncludeDiffs, InstructionFilePath)
RH -> RH : repomix process, ParseTotalTokens(stdout)
RH --> HPB : RepomixResult(path, tokens)
HPB -> HPB : delete temp files (finally)
HPB --> MainForm : result
MainForm -> User : "Saved: path, ~N tokens"
@enduml
```

```plantuml
@startuml
title Components
[MainForm menu] --> [RepomixHandler] : Lean export\n(RepomixOptions.Lean)
[MainForm menu] --> [HandoffPackBuilder] : Handoff pack
[HandoffPackBuilder] --> [IGitRunner]
[HandoffPackBuilder] --> [IRepomixRunner]
[IRepomixRunner] <|.. [RepomixHandler]
[RepomixHandler] --> [IProcessRunner]
[IProcessRunner] --> (repomix CLI)
@enduml
```
