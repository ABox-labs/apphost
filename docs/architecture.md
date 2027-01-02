# Architecture

This document says how the projects reference each other, where code goes, and which rules hold in the code. Read it before you add a project, a host or a type. The concepts are in [model.md](model.md).

## References

- AppHost is generic. It knows no architecture: no kernel, no modules, nothing of VSA.
- AppHost uses the packages of `ABox-labs/core`. Change a shared library there.
- `ABox.Composition` composes the app. Do not write composition logic in AppHost.
- The references to `ABox.Composition.Microsoft` and `ABox.Messages`, and from a host to the core, have `PrivateAssets="none"`. If not, an app does not get the generators.
- A library needs no reference to AppHost. Put the communication code in AppHost.
- A host references only `src/Core/`. The build files, the core and the generator never name a host.
- `src/Generators/` has the target `netstandard2.0`, because the compiler loads it. It has no JSON library, so `Manifest` has its own reader.

## Folders

| Path | Content |
|---|---|
| `src/Core/` | Package `ABox.AppHost`: `Apps/`, `Builder/`, `Hosting/`, `Operations/`, `build/` |
| `src/Hosts/<Name>/` | Package `ABox.AppHost.<Name>`: one host |
| `src/Generators/` | The source generator, in the package `ABox.AppHost` |
| `src/Sdk/` | The MSBuild SDK, package `ABox.AppHost.Sdk`. The samples use its `Hosts.targets` |
| `src/Wrapper/` | The MSBuild SDK of a library, package `ABox.AppHost.Wrapper`: it writes the wrapper app |
| `src/Hosts/<Name>/<Name>.apphost.targets` | The build file of the host. It is optional |
| `samples/Calculator/` | One library (`Core/`) and three apps |
| `samples/Cases/` | One small sample for each discovery |
| `tests/` | The tests: see [testing.md](testing.md) |

- Do not name a source folder `Build/`: on Windows and macOS it is the same folder as `build/`.
- Samples expose only library methods. Their other parts are infrastructure.

## API

- The API is `AppBuilder`, `App` and `Host`. Do not add an entry type, and do not subclass the builder.
- Put each function that controls the app on `IApp`, not on the host.
- Each default is a choice. Register it in `AppHostInstaller` in a form that the app can replace, for example `TryAdd`. A default that depends on the choices of the app goes in `AppBuilder.AddDefaults`.
- A function that adds operations is an extension of `IServiceCollection`, so it is the same in an installer and in `Configure` of the root.
- The builder has only two functions for the composition: `UseRoot` and `UseContainer`. Do not copy a function of `CompositionRoot` to the builder.
- Do not infer the host from the input.

## Hosts

- A host subclass has only its transport. It sends through `Channel`, and never calls a provider or the bus.
- The generator finds each public, concrete subclass of `Host` in a referenced assembly. It writes `new T()`, so the class needs a public constructor with no required parameter.
- `Channel` and `Services` work from `Start` on. The app calls `Stop` only after `Start`.
- `LocalHost` is in the core, so the generator never selects it.
- Only a host of a process listens to Ctrl+C and SIGTERM, with `HostLoop` or `StopSignals`. The base host does not, because an app can run inside another process.
- The body of a web request can be empty without a `Content-Length`, because it can be chunked. Read the body to know.

## Build file of a host

A host can have one build file, `<Name>.apphost.targets`, in the folder of its project. An app that has the host imports it. The file can have three things:

- `AppHostProjectSdk`: the SDK that the app needs. The wrapper writes it into the app.
- Properties. The restore also reads them.
- Targets: build steps of the app.

```xml
<Project>
  <PropertyGroup>
    <AppHostProjectSdk>Microsoft.NET.Sdk.Web</AppHostProjectSdk>
  </PropertyGroup>
</Project>
```

| Host | How the wrapper finds the file |
|---|---|
| A host of AppHost | The packages of the SDK and the wrapper contain the file |
| A host in a project | The library references the project, directly or not. If the library has several target frameworks, only a direct reference works |
| A host in a package | The package has the file in `buildTransitive/`. Its `<PackageId>.targets` there adds the item `AppHostBuildFile`, with the metadata `Host` |

- `tests/Packages/Kiosk/` is a host in a project, and also in a package.
- The build file comes after the targets of the SDK. A property that the SDK reads earlier has no effect.
- Two hosts that need different SDKs give the error `APPHOST012`.
- An app project that you write selects its own SDK. `ABox.AppHost.Sdk` imports the files of the hosts of AppHost. Import the file of another host with `<Import>`, because MSBuild cannot import from its references.
- Put a property that only some apps need in a build file of the library, not of the host. `RequiresAspNetWebAssets` is an example: only Blazor needs it, and it adds a package to the restore.

## Operations

- The key and the effect of an operation are host-neutral. Each host maps them to its own form.
- Values are JSON. Only `OperationText` reads text, by the type of the parameter.
- One name has one target. Two operations with the same full name stop the start.
- Keep one copy of each shared piece in `src/Core/`: command line, names, JSON forms, errors, stop signals.

## Start and stop

- The start order: install, build the container, find the operations, `OnStart`, `Start` of the host. The stop order: `OnStop`, close the channel, `Stop` of the host, wait for the sends, dispose the container. `App` has both orders.
- `App` only orchestrates. Each behavior has its own internal class: `AppLifecycle` has the phase of the app and each permitted move, `AppThread` runs the stop on the thread of the app, and `OperationChannel` routes and counts the sends.
- Do not add a flag to `App`. Add a phase to `AppPhase`, and make the move in `AppLifecycle`.
- `AppLifecycle` never runs code of the app or of the host inside its lock.
- A stop request during the start waits until the start ends.
- `SendDeadline` has the time limit of the stop. The limit starts when the channel closes, so it also frees a host that waits for a send in its `Stop`.
- The limit does not end a handler that blocks its thread, because .NET cannot stop a thread. In such a case the console, pipe and MCP hosts wait for the handler.
- `OnStop` and the `Stop` of a host have no limit of their own.
- The stop waits for each send. A stop inside a send must only ask for the stop, or it waits for itself. `OperationChannel.IsInsideSend` tells if the code is inside a send.
- The queued stop runs without the execution context of the send, so `IsInsideSend` is false there.
- A handler can throw through the bus. `BusSends` makes the error result, because the channel is the edge of the app.

## Exceptions to the code rules

- **Namespace:** all folders of `src/Core/` use `ABox.AppHost`, and the hosts use `ABox.AppHost.Hosts`. It is the public namespace, and a change breaks each app.
- **Tuples:** `Operation.Of` takes tuples, so that a call reads `("a", 2)`. It is public API.
- **`global::`:** the code that the generator writes uses it, because a name of the app can hide a namespace.
