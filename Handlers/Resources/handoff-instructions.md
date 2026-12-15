# Handoff: continue this feature

You are taking over a software task from Claude Code, which is unavailable. This file is a Repomix pack of the project.

What is in the pack:
- The user's global instructions and the project's CLAUDE.md (below this text). Follow them, including the working language and the development workflow they describe.
- The active feature folder under `.doc/` (spec, todo, reviews). `todo.md` lists the tasks; `- [x]` is done, `- [ ]` is open.
- The files changed on the feature branch, in full. These are the files you may need to edit.
- The uncommitted diff (`git_diffs`).

How to work:
- Start with the first unchecked task in `todo.md` unless the user says otherwise. Read `spec.md` for the design.
- You see only the changed files, not the whole repository. If you need another file, ask for it by path; do not invent its content.
- Reply with complete changed files (or clear, minimal diffs), the build/test command to run, and the line to tick in `todo.md`.
- Do not claim a build or test passed: you cannot run them. The user runs them and reports back.
