# VecTool User Guide

## Introduction

VecTool is a desktop utility that prepares your code for Large Language Models (LLMs). It converts complex folder structures into a single, optimized Markdown file that fits into context windows.

## Workflow

```plantuml
@startuml
start
:Launch VecTool;
if (First Run?) then (yes)
  :Create "Vector Store" (Profile);
  :Select Source Folders;
else (no)
  :Select Existing Vector Store;
endif

fork
  :<b>Option A: Export Code</b>;
  :Press Ctrl+M or Click Export;
  :VecTool Scans Files;
  :Applies .gitignore/.vtignore;
  :Generates Markdown;
fork again
  :<b>Option B: Git Changes</b>;
  :Press Ctrl+G;
  :VecTool Runs 'git diff';
  :Generates Prompt with Changes;
fork again
  :<b>Option C: Run Tests</b>;
  :Press Ctrl+T;
  :VecTool Executes Tests;
end fork

:Output Saved to 'Generated' Folder;
:Recent Files Panel Updated;
:Drag & Drop File to LLM;
stop
@enduml
```

## Key Features

### 1. Single-File Export (`Ctrl+M`)

- Combines all source files into one `.md` file.
- **Smart Filtering**: Automatically ignores `bin/`, `obj/`, `.git/`, and rules in your `.gitignore` files.
- **Context Optimization**: Adds file paths and structure information without wasted tokens.

### 2. Git Integration (`Ctrl+G`)

- Generates a summary of uncommitted changes.
- Useful for asking LLMs "What did I just change?" or "Write a commit message for this".

### 3. Unit Test Runner (`Ctrl+T`)

- Runs `dotnet test` in the background.
- Shows real-time progress.
- great for "Red-Green-Refactor" loops with AI.

### 4. Recent Files

- located on the right side of the window.
- **Drag & Drop**: Drag a file directly from the list into your Browser (ChatGPT/Claude).
- **Persistence**: Remembers files for 30 days (configurable).

### 5. Repomix and LLM handoff (`Actions` menu)

Needs [Repomix](https://github.com/yamadashy/repomix) (`npm i -g repomix`, or Node.js for `npx`). Version 1.8.0 is tested. Every success message shows the token count Repomix reported.

- **Export to Repomix** (`Ctrl+R`): the selected folder as one XML file.
- **Repomix Export (Lean)**: same flow, but compressed: signatures only (method bodies dropped), no comments, no empty lines. Good for questions, not for editing. TypeScript, JavaScript, Java and C# are compressed; Kotlin stays whole.
- **LLM Project Overview**: the whole git repository (not only the selected folders), compressed like the lean export, with the project `CLAUDE.md` as header. Use it to ask another LLM chat general questions about the project. If the token count is too large, use the lean export of single folders instead.
- **LLM Handoff Pack**: for when Claude Code is unavailable and another LLM chat has to continue the feature. One file with: an instruction header (handoff text + your `~/.claude/CLAUDE.md` + the project `CLAUDE.md`), the active feature folder under `.doc/` (you confirm or change it in a folder dialog), the files changed on the branch against `master` (else `main`) in full, plus untracked files, and the uncommitted diff. On the base branch itself only uncommitted and untracked files appear.

> **Check the pack before you upload it.** The handoff pack includes untracked files, and `.env`-style files are left out only if they are in `.gitignore`. Repomix's own secret scan stays on, but it is not a guarantee. A folder or file name containing `{` `,` `}` (like `{a,b}`) cannot be matched by Repomix and is left out; VecTool warns about it.

The handoff and overview actions need git (the folder must be inside a repository).

## VecTool Studio (Avalonia)

`VecTool.Studio` is the VecTool UI (the former WinForms UI was removed on 2026-12-17). Not available yet: the prompt library browser. It covers:

- **Vector store profiles**: pick one from the drop-down, type a name and press **Create**, or press **Remove** to delete the selected profile (you are asked first; only the profile entry is removed, never the folders on disk). Your last selection is remembered.
- **Folders**: add source folders to the selected profile.
- **Actions > Convert to MD**: exports the selected folders to one Markdown file. The save dialog suggests `<Generated folder>\<profile>_<branch>_...md`; the finished file appears in Recent Files.
- **Actions menu** (same output naming as WinForms, each action asks where to save and ends with a success message; Cancel in any dialog stops quietly; all items are greyed out while one action runs):
  - **Convert to MD** (`Ctrl+M`), **Get Git Changes** (`Ctrl+G`, writes the git changes file and the MD export side by side), **File Size Summary** (`Ctrl+F`), **Run Tests** (`Ctrl+T`; with several `.sln` files you pick one first).
  - **Export to Repomix** (`Ctrl+R`), **Repomix Export (Lean)**, **LLM Handoff Pack** (you pick the feature folder first), **LLM Project Overview**. On the `master`/`main` branch the handoff message says only uncommitted and untracked files were included. Check the pack for secrets before uploading it.
- **Recent Files tab** (first tab, shown at startup): every generated file with its type (coloured as in WinForms), size, time and **Project** (the profile it belongs to: the profile that exported it, else the profile whose folders contain it). Type in the filter box to filter by file name (the x button clears it), pick a project in the drop-down to see only its files (it lists only projects that have files in the list), sort by clicking a column header (Size and Generated sort by value). Column widths are remembered between runs (saved when the window closes; the File column always fills the rest). A file deleted from disk turns grey and italic; files on a network share are shown as present first and turn grey after a short background check, so an unreachable share never freezes the window. Right-click a row for **Open file in default app**, **Open with...** (the Windows "Choose an app" dialog), **Show in Explorer**, **Copy path to clipboard**, **Remove from recent list** (removes the list entry only, never the file); double-click opens the file. Drag one or more rows into Explorer or a browser chat to copy the files there; drop files onto the list to add them (if a filter hides them, the status line says how many were added but hidden).
- **Selected folders** (on the **Main** tab, per profile): **Select Folders...** adds a folder; select a row, then **Edit Folder...** opens the folder picker at that folder and the folder you pick replaces it at the same position (the order is the export order), and **Remove Folder** removes the row (no confirmation). Every change is saved at once; picking the same or an already listed folder changes nothing.
- **Watched folders** (on the **Main** tab, per profile): **Add Watched Folder...** / **Edit Watched Folder...** (select a row, pick the replacement) / **Remove Watched Folder**. A folder under your user profile is stored and shown with a variable, e.g. `%APPDATA%\VecTool\Generated\...` (also `%LOCALAPPDATA%`, `%USERPROFILE%`). Studio watches these folders (and their subfolders) while it runs, and at start-up adds the files that changed while it was closed (within the retention days). Only files matching `watchedFilePatterns` in `App.config` (default `*.md;*.xml`) are added; the profile's excluded folders and temp files are skipped. Watch specific folders such as a repo's `.doc` folder rather than a whole repo: the list holds at most 200 entries (`recentFilesMaxCount`), and a busy folder pushes older exports out.
  - The WinForms app shares the same list but keeps only 30 entries (its own `recentFilesMaxCount`): once WinForms saves the list, the older entries are gone.
- **Settings tab** (per profile, see "Exclusion Rules" below): tick **language presets**, type **extra folders** and **extra files** (one per line), an **included files** list (see "Include filter" below), see or clear the remembered **test solution**, and read the **Effective exclusions** table to see what the exports will skip and why. Click a column header to sort it; type in the filter box above the table to show only rows whose pattern, kind or source contains the text (the line next to it says "3 of 12 entries"). **Save** stores the profile, **Revert** goes back to the saved values. If you switch profile with unsaved edits, Studio asks "Save changes to '<profile>'?" (Yes saves to the profile you left). **Open .vtignore** (one button per project folder) opens the folder's `.vtignore`; if it does not exist, Studio asks before creating it. A preset marked "update available" has a newer built-in version: **Update** replaces your file and keeps a `.bak-<time>` copy.
- **Single instance**: only one Studio runs per Windows user. Starting a second one brings the running window to the front (restoring it if minimized) and the new one exits, so two instances cannot overwrite each other's profiles. A Debug build and the published build therefore cannot run at the same time.
- Not yet in Studio: prompts browser.

Profiles and recent files are shared with the WinForms app (`%APPDATA%\VecTool\`), so a profile created in one shows up in the other. Start it with `dotnet run --project VecTool.Studio/VecTool.Studio.csproj`; logs are in `VecTool.Studio\bin\Debug\net10.0-windows\Logs\`.

## Configuration

### Exclusion Rules

What an export skips is the union of four layers (every Studio action uses them: all exports, LLM Handoff Pack, LLM Project Overview and the watched-folder scan):

1. **Global**: `excludedFiles` / `excludedFolders` in `App.config`. Only cross-language entries (`.git`, `.idea`, `.vs`, `Logs`, `*.log`, ...). Not editable in the UI yet.
2. **Language presets**: files in `%APPDATA%\VecTool\presets\<name>.json`, seeded on start from the built-ins (`dotnet`, `kotlin`, `flutter`, `node`, `python`; an existing file is never overwritten). A profile ticks zero or more. The Settings tab suggests presets from marker files in the project folders (e.g. `*.csproj` suggests `dotnet`) but never ticks them for you. Presets are plain JSON (`version`, `excludedFiles`, `excludedFolders`, `markers`): edit them or add your own; the next export reads the file again.
3. **Profile extras**: the extra folders and files typed in the Settings tab. An extra that a higher layer already has is marked "already in ..." in the preview and dropped on Save.
4. **Project files** (in each selected folder):
   - **.gitignore**: Standard git rules.
   - **.vtignore**: VecTool-specific overrides, same syntax. Place this in your project root to exclude files from AI export BUT keep them in git (e.g., large documentation, assets).

   A `!` line only negates lines inside these two files; it cannot bring back an entry of layers 1-3 (untick the preset or edit the preset file instead).

**Repomix differences:** the lists and simple `.vtignore` lines are passed to Repomix as `--ignore` globs (Repomix reads `.gitignore` itself). Skipped, with a line in the log: `*.` (files without extension), patterns containing a comma, and in `.vtignore` negations (`!`), comments and blank lines. Only the selected folder's own `.vtignore` is read (for the handoff pack and overview: the git root). Matching can differ in case from the Markdown export. A very long `--ignore` list (more than 6000 characters) is logged as a warning; Windows limits a command line to 8191 characters.

**One-time migration:** the first start of this version rewrites `vectorStoreFolders.json`: entries a profile had copied from the global list are removed (the global list now applies to everyone), your own entries stay as extras, and the old file is kept as `vectorStoreFolders.json.bak-<date>-<time>`. A profile that was created before a newer global entry existed now excludes that entry too (e.g. `*.log`). A new profile starts empty: tick a preset for your language.

### Include filter and test solution

**Include filter** (Settings tab, "Included files", one file-name pattern per line, e.g. `*.cs`, `README.md`): empty means every file, as before. With entries, a file is exported only if it is not excluded **and** its name matches at least one pattern (exclusions win). It applies to Convert to MD, the Markdown half of Git Changes, File Size Summary, Repomix, Repomix Lean and Project Overview. It does not apply to the changes file of Git Changes, the LLM Handoff Pack (which has its own include list) or the watched-folder scan. Patterns match the file name only (no paths), case-insensitively; `*.` means files without an extension.

**Repomix limits:** the list is passed as `--include "**/<pattern>"`. Repomix matches case-sensitively, so `readme.md` does not find `README.md` there (the Markdown export does). Patterns Repomix cannot express are skipped with a warning and a log line: trailing `.`, `,`, `"`, `/`, `\`, `[` and a leading `!`. If none is usable, Repomix exports every file that is not ignored.

**Test solution:** Run Tests finds `*.sln` and `*.slnx` in the selected folders, their repository root and every folder above them. With exactly one hit it runs it; with none or several it opens a file picker, and the picked file is stored in the profile and used without asking while it exists. The Settings tab shows it ("Test solution") and **Clear** forgets it at once.

### File Markers

For fine-grained control, you can add markers to specific files to exclude them.
See [GUIDE-FileMarkers-1.0.md](GUIDE-FileMarkers-1.0.md) for details.

### Storage

- **UI Layout**: `uiState.json` (Widths, fonts).
- **Folder Mappings**: `vectorStoreFolders.json` (default `%APPDATA%\VecTool\vectorStoreFolders.json`, set by `vectorStoreFoldersPath` in `App.config`; `%APPDATA%` and other environment variables are expanded).
