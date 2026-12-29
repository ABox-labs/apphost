# Root folder

This document says why each root file exists and how to maintain it. Read it before you add, change or remove a root file.

Each file in the root folder has an entry in this document. A file with no entry does not belong in the root.

## Rules

- Add a root file only when a tool reads it from the root, or when a real need comes. Do not add a file for a future need.
- Before you add a root file, add its entry here, in the same PR.
- If you remove a root file, remove its entry in the same PR.
- If a file can be in a subfolder, put it there.
- Each entry gives: why the file exists, the tradeoff, and how to maintain it.

## Files

### `README.md`

- **Why:** GitHub shows it on the repository page. The packages also contain it.
- **Tradeoff:** It can repeat `AGENTS.md`. Keep it to the packages, the build and a pointer to `AGENTS.md`.
- **Maintain:** Change it when a package or its use changes.

### `AGENTS.md`

- **Why:** Agents read it from the root at the start of each task.
- **Tradeoff:** Agents read all of it on each task, so each line costs time. It holds no rules, only pointers.
- **Maintain:** Follow `docs/agents.md`.

### `CLAUDE.md`

- **Why:** Claude Code reads it from the root. Its one line imports `AGENTS.md`.
- **Tradeoff:** It is a second file for one tool.
- **Maintain:** Do not add text to it. Put the text in `AGENTS.md` or in `docs/`.

### `LICENSE`

- **Why:** GitHub reads it from the root and shows the license of the repository.
- **Tradeoff:** `src/Directory.Build.props` also names the license, for the packages.
- **Maintain:** If the license changes, change both files in one PR.

### `.editorconfig`

- **Why:** The IDE and the build read the format and style rules from this file. `root = true` stops a search above the repository.
- **Tradeoff:** It is long, and one file holds all rules. The exceptions of a folder are in the `.editorconfig` of that folder, so they are harder to find.
- **Maintain:** It is a base file: follow `docs/workflow.md`.

### `.copier-answers.yml`

- **Why:** `copier update` reads it from the root. It holds the template version and the answers of this repository.
- **Tradeoff:** None.
- **Maintain:** Copier writes it. Do not edit it by hand.

### `.gitignore`

- **Why:** Git reads it from the root. It keeps build output, editor files and secrets out of git.
- **Tradeoff:** A pattern that is too wide can hide a real input file.
- **Maintain:** Add a pattern only for a file that a tool makes. Never ignore a file that the build needs.

### `.gitattributes`

- **Why:** Git reads it from the root. It keeps LF line endings in the repository on each machine, and marks binary files.
- **Tradeoff:** None for one contributor on Windows and Linux. Without it, Windows can commit CRLF and each line shows as changed.
- **Maintain:** Add a line for a new binary file type or a Windows-only script type.

### `global.json`

- **Why:** The `dotnet` command reads it from the root. It selects the SDK band and the test runner `Microsoft.Testing.Platform` for `dotnet test`.
- **Tradeoff:** A machine without an SDK of the band cannot build. `rollForward` `latestFeature` accepts each newer feature band of the same major version.
- **Maintain:** Change the SDK version only for a new major version of .NET, in its own PR.

### `Directory.Build.props`

- **Why:** MSBuild imports it into each project below the root. It holds the target framework, nullable, the output folder `artifacts/` and the build checks.
- **Tradeoff:** A setting here applies to each project. The `Directory.Build.props` files of `src/` and `src/Hosts/` set the values of their projects.
- **Maintain:** Add only a setting that each project needs. Warnings are errors, and the build enforces the style rules of `.editorconfig`.

### `Directory.Packages.props`

- **Why:** NuGet reads the package versions from it, so each package has one version in all projects.
- **Tradeoff:** A project file does not show the version of its packages.
- **Maintain:** Give the `ABox.*` packages of `ABox-labs/core` one version. A release needs a released version of them.

### `nuget.config`

- **Why:** NuGet reads it from the root. It permits only nuget.org, so the sources of a machine have no effect.
- **Tradeoff:** A local package source needs a change of this file, or another file in `RestoreConfigFile`.
- **Maintain:** `tests/Packages/check.sh` copies it and adds the source of the AppHost packages. Keep the element `packageSourceMapping`.

### `ABox.AppHost.slnx`

- **Why:** `dotnet build` and `dotnet test` in the root use it. It lists the projects of `src/`, `samples/` and `tests/`.
- **Tradeoff:** The apps of `tests/Packages/` are not in it, because they use only the packages. `tests/Packages/check.sh` builds them.
- **Maintain:** Add each new project in the PR that adds the project.
