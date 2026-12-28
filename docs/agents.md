# How to change AGENTS.md and docs

This document says how to write and change `AGENTS.md` and the documents in `docs/`. Read it before you add or change a document.

This is a base file: it is the same in all ABox repositories. Change it only in `ABox-labs/template`.

`AGENTS.md` is an index. Agents read it on each task, so it stays short.

## AGENTS.md

- It has one context paragraph, the section "This file", and one section for each subject.
- A section has a heading that names the subject, and a short paragraph of two lines at most.
- The paragraph says what a reader can look for, and which document has it: "If you look for X or Y, read Z."
- `AGENTS.md` gives only context: what a kind of work is, and which document covers it.
- The rules, the details and the steps of that work go in its dedicated document.
- If a new document comes, add it to the paragraph of its subject, or add a section. If the paragraph becomes longer than two lines, split the subject.

## Documents

- Put each document in `docs/`, with one subject in each document.
- Start each document with one paragraph that gives its purpose and when to read it.
- Each rule has one home. Do not write the same rule in two documents.
- Write a rule as an instruction, and give the reason only if a reader needs it.
- Add a document only when a rule needs it. Do not add empty documents or folders.
- Keep only documents that stay true over time: architecture, code, tests, recipes, vocabulary and the spec of each library.
- Plans, decisions and migration notes stay out of the repository.

## Changes

- Change a document in the PR of its subject.
- Do not change these rules during a run of work. Change them between runs.
