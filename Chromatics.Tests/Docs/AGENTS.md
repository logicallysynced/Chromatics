# Documentation tests

Tests that keep the repo's written guides true to the code.

**Belongs here:** checks on `AGENTS.md` files and other developer docs, the changelog, the notices file and the project files.
**Does not belong here:** checks on translations, which live in [Localization](../Localization/AGENTS.md).

## Files

- `AgentGuideTests.cs`: fails when a code folder has no guide, when a guide's file list differs from the folder, when a guide passes 80 lines, or when a relative link is broken.
- `ProjectFileTests.cs`: the changelog starts with the app's version, packages have one version in all projects, and the notices file names every package the app ships.

## Rules

- Find the repo from `[CallerFilePath]`, not from the working directory, which depends on the runner.
- A failure message names the folder and the exact file, so the fix needs no debugging.
