# Code rules

This document gives the C# rules that no analyzer enforces: language rules, the folders of a library, handlers and methods, reuse and platform use. Read it before you write or change C# code, or add a folder to a library. `.editorconfig` holds the format and style rules.

This is a base file: it is the same in all ABox repositories. Change it only in `ABox-labs/core`.

## C#

- No comments in C#. Put the information in a name.
- No tuples. Use a record with names.
- No `global::`.
- A property has the name of its type, if one property of that type exists.
- A type is `internal` until another project or an app needs it.
- One public type in each file. The file has the name of the type.
- Types that have one name and different type parameters share a file, for example `Result` and `Result<T>`.
- The types of one test case can share a file.
- The namespace follows the folder, also in subfolders. IDE0130 checks it. A namespace only organizes the code, so do not base a rule or a check on it.

## Library folders

These rules are for a library, not for an app. A concept is a term of `docs/vocabulary.md`. A person checks these rules.

```text
src/<Library>/
  <Library>Installer.cs  entry point and library setup
  <Concept>/
    <Base>.cs            base types of the concept
    <Detail>/            implementations, variants, generics
```

- The root folder holds only the entry points and the setup of the full library.
- Each concept has one folder. The folder has the name of the concept, not of a layer such as `Contracts`.
- The root of a concept folder holds its base types. The details go in subfolders, one level deep.
- Concepts have no circular dependency, also not through other concepts. A subfolder counts as part of its concept.
- A concept does not use a type of the root folder. If it must, move that type to a concept.
- A folder does not have the name of a type in the library. The compiler can read the name as the namespace.
- A library with one concept has no concept folder. All its files stay in the root folder.

## Handlers and methods

- A handler reads as a list of steps. Each step is one call.
- A method does one step, or calls private methods that name its steps.

## Reuse

1. Before you write a helper, search for its job: the verb and the noun, for example `ReadConfig`.
2. If the code exists, use it. If it is in the wrong place, move it first, in its own PR.
3. On the second copy, extract the code to one home. Do not extract on the first use.
4. Do not add an interface, a base class, a factory or a wrapper with one implementation.

## Platform

1. Use the standard .NET, SDK, MSBuild, NuGet or Roslyn mechanism, with its defaults.
2. If it does not fit, examine the design first. The design often needs the change, not the platform.
3. If the design needs a custom mechanism, add a decision to the plan. Name the standard option that failed.
4. If a fix fails two times, stop. Write down what the platform does, then change the approach.
