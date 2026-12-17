# Spec review — Recent Files bundle

Reviewed: `spec.md` against `001 issue.md` and the code it names (done in the same session as the spec, not with fresh eyes).

## Summary & verdict

**Needs changes (small).** The design is consistent (§3 matches the diagrams, nothing beyond the request). Two findings would make
a test or a feature fail as written (F1, F2), two can silently destroy data or show wrong state (F3, F4). The rest are wording gaps.

## Findings

| # | Severity | Where | Finding |
| --- | --- | --- | --- |
| F1 | Medium | §3 C, §5 | The "nothing usable → `ArgumentException`" example cannot happen. The suffix is appended **before** sanitizing, so `finalName` is never empty (`".md"` → base `""` → `"_test-results.md"` → trimmed to `"test-results.md"`). Worse: `OutputNaming.SanitizeFileName` trims `_` at the edges, so the leading `_` of the suffix is eaten (`"a_test-results.md"` is fine, a bare suffix loses it). |
| F2 | Medium | §3 A | `UiStateConfig.UiState.RecentFilesColumnWidths` is `Dictionary<string, int>`, the spec's store/`ColumnWidthState` use `double`. Pick one: ints in the store interface (`ToSave` already rounds), `ToApply` converts to `DataGridLength`. |
| F3 | Medium | §3 A, §4 | `ToSave` writes "every header except File". If the Recent Files tab was never shown (or is not attached) when the window closes, `ActualWidth` is 0/NaN and the good saved widths are **overwritten with 0**. `ToSave` must skip non-finite and `< MinWidth` values. `MinWidth` is not defined in the spec (use a const, e.g. 20). |
| F4 | Medium | §3 D | `CheckNetwork` marks a whole share missing when `DirectoryExists(root)` is false. `Directory.Exists` also returns false on "access denied", so a share where the user may open files but not list the root would grey out files that are fine. |
| F5 | Medium | §3 D | The worker can throw (path too long, IO error). With `Task.Run` the exception vanishes, no results are posted, rows stay "assumed present" forever and nothing is logged. |
| F6 | Medium | §2 | Affected files incomplete: `RecentFilesViewModel` gets a new constructor parameter (`IBackgroundRunner`); `VecTool.Studio.Tests/MainWindowViewModelTests.cs:49` calls it and is not listed. The 7 existing `AddDroppedFiles` tests (`RecentFilesViewModelTests.cs:462-534`) switch to `AddDroppedFilesAsync`. `IFileShellService` has one implementation only (checked), `IWatchedFileSystem` fakes: `FakeWatchedFileSystem` (listed) + NSubstitute mocks (no change). |
| F7 | Low | §3 D | Drag deferral is vague ("also called through the drag deferral"). Define it: while `IsDragging`, `ApplyNetworkResults` writes the cache at once and sets `_refreshDeferred`; the deferred `Rebuild()` after the drag starts one more check, which finds no difference and ends. The test row "no second check" then applies only to the non-drag case. |
| F8 | Low | §3 E | Disposing the previous `_dragFiles` can hit a list that a drag in progress still holds (`var files = _dragFiles`, `RecentFilesView.axaml.cs:208`). Do not dispose while `IsDragging`. |
| F9 | Low | §3 A | `UiStateConfig.Save` swallows every exception without a log: a failed width save is invisible. Accept, or let the store log when the file is not writable. |
| F10 | Low | §5 | Missing test rows: mixed local + network files in one rebuild; cache pruned to the current file set; cancelled check posts nothing; worker exception (F5). |
| F11 | Low | §5 | "Example Mapping: proposed no (to be confirmed)": the user confirmed **no** (2026-12-17). Update the line. |

Checked and fine: `uiState.json` lands in `%APPDATA%\VecTool\` (`App.config` sets `vectorStoreFoldersPath` there); `RecentFileItemViewModel`
does no IO itself; `OutputPathSuggester` is the only caller of `BuildOutputPath`, and no test calls it yet; `ProjectResolver` wrapper keeps old tests valid.

## Proposed spec changes

```diff
 ### C. Output manager cleanup
-*   Sanitizing via `OutputNaming.SanitizeFileName`; when it returns null → `ArgumentException` (nothing usable in the name).
+*   Sanitize the base name first via `OutputNaming.SanitizeFileName` (null → `ArgumentException`), then append the type suffix.
+    The suffix is never passed through the sanitizer (it keeps its leading `_`).
```
```diff
 §5 table, row C
-| `("a<b", MarkdownExport)` → sanitized name + type suffix, no folder; name with nothing usable → `ArgumentException` |
+| `("a<b", MarkdownExport)` → `a_b` + suffix, no folder; `("<>", x)` and `(".md", x)` → `ArgumentException` |
```
```diff
 §3 A
-    IReadOnlyDictionary<string, double> LoadColumnWidths();
-    void SaveColumnWidths(IReadOnlyDictionary<string, double> widths);
+    IReadOnlyDictionary<string, int> LoadColumnWidths();     // matches UiState.RecentFilesColumnWidths
+    void SaveColumnWidths(IReadOnlyDictionary<string, int> widths);
-    public const string FillColumn = "File";
+    public const string FillColumn = "File";
+    public const double MinWidth = 20;
-    // Widths to save: every header except FillColumn, rounded to whole pixels.
+    // Widths to save: every header except FillColumn, rounded to whole pixels; non-finite or < MinWidth skipped (tab never shown).
```
```diff
 §3 D CheckNetwork
-    Per root: `DirectoryExists(root)` false → all its files missing, no per-file calls
+    Per root: `DirectoryExists(root)` false and `FileExists(first file of the root)` false → all its files missing, no more per-file calls
+    (two timeouts per dead share at most; a share whose root cannot be listed but whose files open is not greyed).
+    The whole method is in try/catch: on an exception log a warning and post nothing.
```
```diff
 §2 Modify
+*   `VecTool.Studio.Tests/MainWindowViewModelTests.cs` — new constructor parameter (`FakeBackgroundRunner`).
```
Also: F7 wording into §3 D, F8 into §3 E, F10 rows into §5, F11 line in §5.
