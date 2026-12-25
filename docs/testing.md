# Testing

This document says how to write a test and how to run the tests. Read it before you add or change a test, and before you open a PR.

## Where tests go

| Path | Content |
|---|---|
| `tests/AppHost.Tests/` | One test class for each concern |
| `tests/Apps/` | Small apps with a manifest, for the tests of two apps in one process |
| `tests/Packages/` | Apps that use only the packages |

- The type scan reads the full test assembly, so a validator or a hook in it runs in each test app. It must do nothing in the other tests.

## Write a test

- Test the public API, with one behavior in each test.
- Name a test as a sentence that gives the behavior and the condition, for example `A_container_without_the_shared_libraries_gives_a_clear_error`.
- Choose the first test kind that shows the behavior: in process first, the package check last.

## Run the tests

- Before you report a change, run `dotnet test --solution ABox.AppHost.slnx`.
- If you changed a project, a build file or the public API, run `tests/Packages/check.sh`.
- Make sure that `README.md` and `docs/` describe the current state.
