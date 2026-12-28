# Workflow

This document says how a change reaches `main`, how the packages get a version and reach nuget.org, and how the repository takes a new version of the shared files. Read it before you make a branch, a release, a breaking change or a change of a workflow.

This is a base file: it is the same in all ABox repositories. Change it only in `ABox-labs/template`.

```text
branch → PR → dev    publishes a preview, for example 0.1.1-preview.3
dev    → PR → main   publishes a release, for example 0.1.1
```

## Branches

- `dev` and `main` are the only permanent branches. Do not push to them.
- Make one short branch from `dev` for each change, and open a PR to `dev`.
- Merge only if the check `ci` is green. Delete the short branch after the merge.
- Only `dev` can merge into `main`. The owner merges that PR, and the merge is the approval of the release.
- Merge `dev` into `main` with a merge commit. A squash makes the two branches diverge.

## Versions

- All packages of the repository have one version. `scripts/version.sh` calculates it from the git tags, so do not edit a patch or preview number.
- A merge publishes only if it can change a package. The `paths` of `publish.yml` give the files. A change of documents publishes nothing.
- To publish without such a change, start the workflow "Publish" by hand on `dev` or `main`.
- A released package never depends on a preview package. The check of the PR to `main` refuses it.
- A new version never requires a PR in another repository. A repository takes a version only when it needs the change.

## Breaking changes

The check of each PR runs `scripts/compatibility.sh`. It compares the API with the last release of the same minor version. If your change must break that API:

1. In the same PR, increase the minor version in the `Version` property in `src/`, for example from `0.1.0` to `0.2.0`. The last number is always 0.
2. Until `0.2.0` is released, more breaking changes need no new number.

## A failed publish

Run the failed run again. It uses the same version. Do not merge another change first: the check needs each release on nuget.org.

## Shared files

[ABox-labs/template](https://github.com/ABox-labs/template) is the home of the base files. Its README has the list. `.copier-answers.yml` holds the version of the template that this repository uses.

1. To change a base file, change it in the template.
2. To take a new version, run `uvx copier update` in the next normal PR. Do not open a PR only for the update.
3. In the same PR, correct the code that breaks a changed rule.

Do not edit `.copier-answers.yml` by hand: an update reads it to find the differences.

## Exceptions

- **Format or style:** put an `.editorconfig` in the subfolder, with a comment that gives the reason. Do not set `root` in it.
- **C# rule:** put it in `docs/architecture.md`, with the reason.

If two repositories need the same exception, change the base file.
