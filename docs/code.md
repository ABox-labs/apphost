# Code rules

This document gives the C# rules that no analyzer enforces: language rules, handlers and methods, reuse and platform use. Read it before you write or change C# code. `.editorconfig` holds the format and style rules.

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
- The namespace follows the folder. An `.editorconfig` in a subfolder gives an exception.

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
