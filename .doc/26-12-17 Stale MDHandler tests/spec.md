# Spec — Stale MDHandler tests

## 1. Context & Goal

The 5 known red tests in `UnitTests` test `Handlers/MDHandler.cs`, which is correct and in use by VecTool.Studio. The tests assert an older output format, older error message wording and a progress call the handler never makes (see `001 issue.md`). Goal: bring the 5 tests in line with the current behavior so `UnitTests` is fully green. No production code changes.

Decisions (2026-12-17): progress test checks `WorkStart` + `WorkFinish` only (no `UpdateStatus`); format tests parse the output as XML; no Example Mapping (no rule is new or changed).

## 2. Affected Files

- Modify `UnitTests/Handlers/ConvertSelectedFoldersToMDTests.cs` — `ExportSelectedFoldersToMarkdown_MultipleFolders_ShouldIncludeAllInMarkdown`, `ExportSelectedFoldersToMarkdown_WithSubfolders_ShouldIncludeAllFiles`.
- Modify `UnitTests/Handlers/MarkdownExportHandlerMockTests.cs` — `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` (`TestCase` rows for `null` and `[]`), `ExportSelectedFolders_UpdatesUiProgress`.
- Modify `CLAUDE.md` (project, gitignored) — "Known red tests" line: no known red tests in `UnitTests` after the fix (with the new measured counts).
- No change: `Handlers/MDHandler.cs`, `Handlers/Export/XmlMarkdownWriter.cs`.

## 3. Architecture & Data Flow

No design change. The tests observe the existing flow: `MDHandler.ExportSelectedFolders(outputPath, config)` validates input, calls `IUserInterface.WorkStart`, enumerates files per folder (exclusion-aware), collects metadata, writes via `XmlMarkdownWriter`, registers the file in recent files, and calls `WorkFinish` in `finally`.

Output shape the format tests rely on:

```
<?xml version="1.0" encoding="utf-8"?>
<codebase version="..." totalFiles="N" totalLoc="..." ...>
<file path="..." ...>
  <content><![CDATA[
```lang
<file content>
```
]]></content>
</file>
...
</codebase>
```

Format tests: load the output with `XDocument.Load`, read `codebase/@totalFiles`, the `file` elements, their `path` attribute and `content` element value. Assertions stay Shouldly.

## 4. Edge Cases & Risks

- XML parse depends on test content not containing `]]>` or invalid XML characters; test content is fixed short text, so safe. If the writer ever breaks XML escaping, the parse fails, which is the intent.
- `path` may be absolute or relative: assert with `EndsWith(fileName)` (and for the subfolder file, that it contains the subfolder name), not equality.
- File order in output follows enumeration order; assertions must not depend on order.
- Error message assertions use `ShouldContain(..., Case.Insensitive)`; the expected text is `"Folder list cannot be null or empty"` for both the `null` and `[]` rows (the handler treats a null `FolderPaths` the same, the test maps `null` to an empty list).
- Tests write to `%TEMP%` folders via the existing setup/teardown; unchanged.

## 5. Verification Strategy — Rules & Examples

Example Mapping: none (no rule new or changed; plain NUnit tests in `UnitTests`).

Required tests (all existing, rewritten):

| Test | Input | Expected |
|---|---|---|
| `ExportSelectedFoldersToMarkdown_MultipleFolders_ShouldIncludeAllInMarkdown` | 2 folders, 1 file each | Output parses as XML; `totalFiles` = 2; one `file` element whose `path` ends with each file name; each `content` contains that file's text. |
| `ExportSelectedFoldersToMarkdown_WithSubfolders_ShouldIncludeAllFiles` | 1 folder with 1 file + 1 subfolder with 1 file | Output parses as XML; `totalFiles` = 2; `file` element for the main file and for the sub file (its `path` contains the subfolder name); contents present. |
| `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` | `FolderPaths` null → empty list; `[]` | `ArgumentException`, message contains "Folder list cannot be null or empty". Output path rows unchanged. |
| `ExportSelectedFolders_UpdatesUiProgress` | 1 file via mocked traverser | `WorkStart` received once, `WorkFinish` received once; no `UpdateStatus` assertion. |

Done when: `dotnet test UnitTests/UnitTests.csproj` reports 0 failures (expected 505 pass, 3 skipped; the timing-sensitive `ShouldPerformWellOnLargeProjects` may need a rerun on a cold build), and `VecTool.Studio.Tests` stays green.

Manual check: none — test-only change, no production code or app behavior changes.

## 6. Diagrams

```plantuml
@startuml
title MDHandler export as observed by the fixed tests
actor Test
participant MDHandler
participant "IUserInterface\n(mock)" as UI
participant "XmlMarkdownWriter" as W
database "output file" as F

Test -> MDHandler : ExportSelectedFolders(outputPath, config)
alt FolderPaths null or empty
  MDHandler --> Test : ArgumentException\n"Folder list cannot be null or empty"
else valid
  MDHandler -> UI : WorkStart("Exporting to MD", folders)
  MDHandler -> MDHandler : enumerate files + collect metadata
  MDHandler -> W : WriteDocumentMetadata / WriteFileMetadata* / WriteDocumentFooter
  W -> F : <codebase><file path=...><content>CDATA</content></file>*</codebase>
  MDHandler -> UI : WorkFinish()
  Test -> F : XDocument.Load
  Test -> Test : assert totalFiles, file paths, contents
end
@enduml
```
