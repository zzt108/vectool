# Spec review — LLM handoff export

Reviewed: `001 request.md`, `spec.md` against `RepomixHandler`, `IGitRunner`, `GitRunner*`, `FakeGitRunner`, `ProcessRunner`, `MainForm.MenuActions.cs`, `MainForm.Designer.cs`, `Handlers.csproj`, and the installed Repomix 1.8.0 (run via `npx --no-install`).

## Summary & verdict

**Needs changes before Phase 2.** The design is sound and in scope, but 3 findings would break the build or the tests as specified (F1, F2, F3), and one would silently break the token count (F4). The rest are small.

| # | Finding | Severity |
|---|---|---|
| F1 | `GitRunner` does not implement `IGitRunner` | High |
| F2 | `HandoffPackBuilderTests` cannot run without Repomix installed | High |
| F3 | `Handlers.csproj` has no embedded-resource entry; missing from §2 | Medium |
| F4 | Repomix stdout contains ANSI colour codes; token parser fails on real output | High |
| F5 | `git diff --name-only` quotes non-ASCII paths (accents) | Medium |
| F6 | Long include list: simpler solution via `--config` temp file | Medium |
| F7 | Spec inconsistency: who knows the repo root in `MainForm` | Medium |
| F8 | `FakeGitRunner` and a real-git test missing from §2 / §5 | Medium |
| F9 | Secrets note: Repomix security check is on by default | Low |
| F10 | `CLAUDE.md` in the pack costs tokens | Low |
| F11 | Lean export output name equals the normal export name | Low |
| F12 | Submodule / directory entries in the changed-file list | Low |
| F13 | Unverified version claims in §4 | Low |

## Findings

### F1 — `GitRunner` does not implement `IGitRunner` (High)
`public sealed partial class GitRunner` has no `: IGitRunner`. Only `FakeGitRunner` implements the interface; nothing in production uses it. §2 says "add `GetRepoRootAsync` ... to `IGitRunner` and `GitRunner.Commands.cs`", which would add methods to two unrelated types. `HandoffPackBuilder` would receive an `IGitRunner` that the app cannot construct.
Also: `GitRunner` is bound to one `workingDirectory` in its ctor, while `IGitRunner.GetCurrentBranchAsync(string workingDirectory, ...)` takes it per call.
**Proposal:** §2/§3 state explicitly: `GitRunner : IGitRunner`; the new interface methods take `workingDirectory` like the existing one (`GetRepoRootAsync(string dir)`, `GetChangedFilesAsync(string repoRoot, string baseBranch)`, `BranchExistsAsync(string repoRoot, string name)`); the implementation creates a `new GitRunner(dir)` per call, as the existing overload does. `MainForm` passes `new GitRunner(folder)` to the builder.

### F2 — Builder tests need a seam above `RepomixHandler` (High)
§5 says "`RepomixHandler` behind a seam or a substituted `IProcessRunner`". With a fake `IProcessRunner` the handler still calls `IsRepomixAvailableAsync`, which looks for `repomix`/`npx` in the real `PATH` with `File.Exists`. On a machine without them the handler returns `null` before the fake runs, so "temp file deleted when Repomix fails", "include list is `a,b`" and "instruction file content" are untestable (or pass only on the author's machine).
**Proposal:** `HandoffPackBuilder` depends on a small interface `IRepomixRunner` (`RunRepomixAsync(...)`), implemented by `RepomixHandler`. Tests substitute it with NSubstitute and assert on the `RepomixOptions` it receives, and read the temp instruction file inside the substitute's callback. One interface, one implementation, justified by testability (not a YAGNI breach).

### F3 — Embedded resource needs a csproj entry (Medium)
`Handlers.csproj` has no `EmbeddedResource`; the SDK does not embed `.md` by default. Without `<EmbeddedResource Include="Resources\handoff-instructions.md" />`, loading it fails at run time with `null`.
**Proposal:** add `Handlers/Handlers.csproj` to §2 (embedded resource, and `InternalsVisibleTo` as `<InternalsVisibleTo Include="UnitTests" />`; the repo currently has it only in `OaiUI/Properties/AssemblyInfo.cs`). Add a test: resource loads and is non-empty.

### F4 — Token parser fails on real Repomix output (High, measured)
Measured with Repomix 1.8.0 through a pipe (no TTY), the summary line is:
```
^[[37m Total Tokens:^[[39m ^[[37m429^[[39m tokens
```
ANSI colour codes sit between `Total Tokens:` and the number, and the spinner lines are full of cursor escapes. The spec's test input `"Total Tokens: 12,345 tokens"` is clean text that Repomix does not produce, so the unit test would pass while the feature always shows "token count unknown".
**Proposal:** `ParseTotalTokens` strips ANSI (`\x1B\[[0-9;?]*[A-Za-z]`) first, then matches `Total Tokens:\s*([\d.,]+)\s*tokens`. Add the measured raw line above as a test case. Setting `NO_COLOR=1` via the process runner would also work, but `IProcessRunner.RunAsync` has no environment parameter, so stripping is cheaper.

### F5 — Non-ASCII file names are quoted by git (Medium)
`git diff --name-only` prints `"src/\303\251l.cs"` for accented names unless `core.quotepath=false`. The user's work has Hungarian names; the path would not match any file and the file would silently drop out of the pack.
**Proposal:** run git with `-c core.quotepath=false` (or `-z` and split on NUL). Add to §4 and to the real-git test (F8).

### F6 — Use a temp `--config` file instead of a long `--include` argument (Medium)
§3/§4 builds `--include "a,b,c"`, then needs: a ~200-file threshold, a fallback to `dir/**` per top-level folder (which pulls unchanged files in full, against the "spare tokens" goal), and skipping files with commas. Repomix has `-c, --config <path>`, and its config file takes `include` as a JSON array and `output.instructionFilePath`. A temp JSON file removes the command-line limit, the comma problem and the fallback.
**Proposal:** write one temp `repomix.handoff.json` (include array, instruction path, `removeEmptyLines`, `includeDiffs`) next to the temp instruction file, pass `--config`, delete both in `finally`. Cost: the handler gets a second input path (config vs flags); verify on 1.8.0 that `--config` merges with `--output`/`--style` flags and that `include` globs behave the same. If the user prefers fewer moving parts, keep flags and drop the fallback in favour of a hard error above N files.

### F7 — Repo root is unknown to `MainForm` (Medium)
Diagram: `MainForm -> HPB : FindActiveFeatureFolder(repoRoot)`. But `BuildAsync` takes `anyFolderInRepo`, the repo root is only resolved inside the builder, and the spec does not say where the starting folder comes from (the existing handler uses `selectedFolders.First()`; handoff may be used with nothing selected).
**Proposal:** `HandoffPackBuilder.ResolveRepoRootAsync(anyFolder)` is public; `MainForm` calls it with `selectedFolders.First()` (error message if none selected, same as the existing action), then `FindActiveFeatureFolder(root)`, dialog, `BuildAsync(root, ...)`. Fix the diagram and signature accordingly. Also state the default output file name (existing action uses `RecentFilesOutputManager.BuildOutputPath` + `SaveFileDialog`).

### F8 — Test fake and real-git test missing (Medium)
- `UnitTests/Fakes/FakeGitRunner.cs` implements `IGitRunner`; adding interface methods breaks the build. Add it to §2 (modify).
- The union / dedupe / delete-filter / quotepath logic lives where git output is parsed. If it is in `GitRunner`, mocking `IGitRunner` never tests it. **Proposal:** parsing in `GitRunner.GetChangedFilesAsync`, covered by one integration test on a temp `git init` repo (committed, uncommitted, untracked, deleted, accented name). Use `--diff-filter=d` instead of probing `File.Exists`.
- Base branch edge: on `master` itself `master...HEAD` is empty; only uncommitted files appear. Say so in §4 (allowed, shown in the message).

### F9 — Secrets note is more pessimistic than needed (Low)
Repomix runs a security check by default (`--no-security-check` exists to disable it) and leaves out files it flags. §4 "Secrets" can say: the check is on, the handler never passes `--no-security-check`, the USER_GUIDE still advises checking the pack. Add a test that the arguments never contain `--no-security-check`.

### F10 — `CLAUDE.md` size (Low, decision for the user)
The instruction header includes the full project `CLAUDE.md` (this repo's file is long: 6-phase workflow, tone rules). It is read on every upload and the goal is minimal tokens. Option: include it whole (simple, the other LLM follows the workflow) or only up to a marker. Recommendation: whole, and measure the token cost in the manual check; revisit if it is more than ~10% of the pack.

### F11 — Lean file name (Low)
The lean export reuses `RecentFileType.Repomix_Xml`, so the default file name equals the normal export's. **Proposal:** default name gets a `_lean` suffix; handoff uses `_handoff`. No new enum value needed unless the recent-files panel must tell them apart (then it is a larger change; leave out).

### F12 — Directory entries in the changed list (Low)
In a repo with submodules (`LogCtx`), `git diff --name-only` lists the submodule path, which is a directory. As an `include` pattern it would pack the whole submodule. **Proposal:** drop entries that are directories (`Directory.Exists`); mention in §4.

### F13 — Unverified claims in §4 (Low)
"`--compress` needs Repomix ≥ 0.2.x" is not checked. Measured: 1.8.0 supports `--compress`, `--remove-comments`, `--remove-empty-lines`, `--include`, `--instruction-file-path`, `--include-diffs`, `--config`, `--stdin`. **Proposal:** write "tested with 1.8.0" and drop the invented lower bound; the error hint stays.

## Proposed spec changes (wording)

```diff
 ## 2. Affected Files
 Modify:
-- `Core/Abstractions/IGitRunner.cs`, `Core/GitRunner/GitRunner.Commands.cs` — `GetRepoRootAsync`, `GetChangedFilesAsync`, `BranchExistsAsync` (if missing).
+- `Core/Abstractions/IGitRunner.cs` — `GetRepoRootAsync(dir)`, `GetChangedFilesAsync(repoRoot, baseBranch)`, `BranchExistsAsync(repoRoot, name)`.
+- `Core/GitRunner/GitRunner.Core.cs` / `.Commands.cs` — `GitRunner : IGitRunner`, implementations (git run with `-c core.quotepath=false`).
+- `UnitTests/Fakes/FakeGitRunner.cs` — new interface methods.
+- `Handlers/Handlers.csproj` — embedded resource, `InternalsVisibleTo UnitTests`.
 Create:
+- `Handlers/IRepomixRunner.cs` — seam used by `HandoffPackBuilder`; `RepomixHandler : IRepomixRunner`.
+- `UnitTests/Core/GitRunnerChangedFilesTests.cs` — temp `git init` repo.
```

```diff
 ## 4. Edge Cases & Risks
-- **Token count missing:** stdout format can change; `ParseTotalTokens` returns `null` ...
+- **Token count:** Repomix stdout contains ANSI colour codes (measured on 1.8.0); `ParseTotalTokens` strips them first. Returns `null` if the line is missing; never fails the export.
```

```diff
 ## 5. Verification Strategy
-  - `RepomixTokenParserTests`: `"Total Tokens: 12,345 tokens"` → 12345; ...
+  - `RepomixTokenParserTests`: raw line `"\u001b[37m Total Tokens:\u001b[39m \u001b[37m429\u001b[39m tokens"` → 429; `"Total Tokens: 12,345 tokens"` → 12345; ...
+  - arguments never contain `--no-security-check`.
```

## Open decisions for the user
- F6: `--config` temp file (recommended) or keep flags with a hard limit.
- F10: whole `CLAUDE.md` in the pack (recommended) or trimmed.
- F2: accept the `IRepomixRunner` seam (recommended).
