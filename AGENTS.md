# AppHost

Read `README.md`, then `docs/model.md`. The code uses only the names of the model.

## Rules

- AppHost is generic. It knows no architecture: no kernel, no modules, nothing of VSA.
- The API is `AppBuilder`, `App` and `AppHost`. Do not add an entry type, and do not subclass the builder.
- Put each function that controls the app on `IApp`, not on the host.
- A host subclass has only its transport. It sends through `Channel`, and never calls a provider or the bus.
- Do not name a host in the build files, the core or the generator.
- Do not infer the host from the input.
- The key and the effect of an operation are host-neutral. Each host maps them to its own form.
- Values are JSON. Only `OperationText` reads text, by the type of the parameter.
- Each default is a choice. Register it with `TryAdd` after the steps of the app.
- Keep one copy of each shared piece in `src/Core/`: command line, names, JSON forms, errors, stop signals.
- One name has one target. Two operations with the same full name stop the start.
- A library needs no reference to AppHost. Put the communication code in AppHost.
- Samples expose only library methods. Their other parts are infrastructure.
- In a namespace that starts with `ABox.`, put the `using` after the namespace line.
- The shared libraries are in `ABox-labs/core`. Change them there.

## Layout

| Path | Content |
|---|---|
| `src/Core/` | Package `ABox.AppHost`: `Apps/`, `Builder/`, `Hosting/`, `Operations/`, `build/` |
| `src/Hosts/<Name>/` | Package `ABox.AppHost.<Name>`: one host |
| `src/Generators/` | The source generator, in the package `ABox.AppHost` |
| `src/Sdk/` | The MSBuild SDK, package `ABox.AppHost.Sdk`. The samples use its `Hosts.targets` |
| `src/Wrapper/` | The MSBuild SDK of a library, package `ABox.AppHost.Wrapper`: it writes the wrapper app |
| `samples/Calculator/` | One library (`Core/`) and three apps |
| `samples/Cases/` | One small sample for each discovery |
| `tests/AppHost.Tests/` | One test class for each concern |
| `tests/Packages/` | Apps that use only the packages |

Do not name a source folder `Build/`: on Windows and macOS it is the same folder as `build/`.

## Before you report a change

1. Run `dotnet test --solution ABox.AppHost.slnx`.
2. If you changed a project or a build file, run `tests/Packages/check.sh`.
3. Make sure that `README.md` and `docs/` describe the current state.
