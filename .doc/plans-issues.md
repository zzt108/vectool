# Backlog — plans and issues

## Open

- **MD export finds 0 files when the app is started from another working directory (2026-12-15).** Root cause found: `Utils/MimeTypeProvider.cs` loads `Config\mimeTypes.json`, `newExtensions.json`, `mdTags.json` relative to the current directory. `dotnet run` from the repo root makes the static constructor throw; `FileValidator.IsFileValid` swallows the exception (`catch { return false; }`) and every file looks "invalid or binary" (Studio Trace log: "Invalid or binary file" ×3). Unit tests pass because the test host's working directory is the bin folder. Fix: resolve the paths against `AppContext.BaseDirectory`; also log instead of swallowing in `IsFileValid`. **Fixed in the Avalonia S1 branch** (`MimeTypeProvider` uses `AppContext.BaseDirectory`, `IsFileValid` logs; test `MimeTypeProviderWorkingDirTests`); real-app re-run pending.
- **`RecentFilesOutputManager.BuildOutputPath` returns a bare file name without a date** (no folder), so WinForms' save dialog starts in the working directory. Studio works around it in `OutputPathSuggester`.
- **Recent files entry has `fileSizeBytes: 0`** after an MD export (seen in the same check).
