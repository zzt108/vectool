# Issue: two Studio instances overwrite each other's profiles

Found in the S3b manual check (2026-12-17). Two Studio instances ran at the same time (started 10:04 and 10:11). The 10:04 instance still held the old profile list in memory; its Clear at 10:39:09 saved that whole list to `vectorStoreFolders.json` and overwrote the new profile (its folders and include list were lost).

Cause: every save writes the whole file from the instance's memory (`ProfileStore.SaveAll` -> `File.WriteAllText`); `VecTool.Studio/Program.cs` has no single-instance guard.

Decisions (2026-12-17): option A, a single-instance guard. The second launch brings the first window to the front and exits silently; one mutex per Windows user; Example Mapping with one small rule.
