# 001 — Stale MDHandler tests (5 known red tests)

Raised 2026-12-17 during the `chore/remove-oaiui` PR. Decision: fix them (not delete), on a separate branch, not in the OaiUI PR.

The 5 known failures in `UnitTests` all test `Handlers/MDHandler.cs` (live code, used by VecTool.Studio via `MarkdownExporter`, `GitChangesExporter`, `HandlerFactory`). The tests are stale, not the code:

| Test | File | Cause |
|---|---|---|
| `ExportSelectedFoldersToMarkdown_MultipleFolders_ShouldIncludeAllInMarkdown` | `UnitTests/Handlers/ConvertSelectedFoldersToMDTests.cs:30` | Expects `# Folder: X` / `## File: Y` headings; output is now the XML wrapper (`<codebase>` / `<file path=...>` / CDATA) written by `Handlers/Export/XmlMarkdownWriter.cs`. |
| `ExportSelectedFoldersToMarkdown_WithSubfolders_ShouldIncludeAllFiles` | same file, `:61` | Same as above. |
| `ExportSelectedFolders_InvalidInput_ThrowsArgumentException` (cases `null` and `[]`) | `UnitTests/Handlers/MarkdownExportHandlerMockTests.cs:208-209` | Expects "Folder list cannot be empty"; code (`MDHandler.cs:47`) says "Folder list cannot be null or empty". |
| `ExportSelectedFolders_UpdatesUiProgress` | same file, `:238` | Expects `IUserInterface.UpdateStatus(..."Enumerating"...)`; `MDHandler` only calls `WorkStart` and `WorkFinish`, never `UpdateStatus`. |
