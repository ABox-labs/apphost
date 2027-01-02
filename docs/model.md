# Domain model

AppHost gives any .NET app or library one entry point: select a host, compose the app, run it. This document defines the concepts and the rules between them. The code uses only these names.

```text
code outside the app ── IApp ──────┐
                                   ▼
transport ── Host subclass ─────► operation channel ──► catalog ──► bus ──► handler ──► library
                                                           ▲
                                                        providers
code inside the app ── IApp (send, request a stop)
```

## Concepts

| Concept | Meaning |
|---|---|
| `AppBuilder<TApp>` | Composes one app, creates it and starts it |
| `App`, `IApp` | The one handle of an app: lifecycle, container and send |
| `Host` | One transport: makes an `Operation` from the input, and the output from the result |
| Operation channel | An `IOperationChannel`: finds the operation, makes its message and sends it to the bus |
| `LocalHost` | A host with no transport, for tests and shells |
| Wrapper | The app that the build of a library makes |
| Manifest | `apphost.json`: hosted app, hosts and discovery, read at build time |
| Composition | The services and operations of the app, from `ABox.Composition` |
| Installer | The entry of a library or an app: it registers services and operations |
| `Operation` | A call from a transport: a name and JSON values |
| `OperationInfo` | Name, parameters, result and effect of an operation |
| Hosted app | The project that AppHost runs, and the projects that it references |
| Discovery | How AppHost finds the operations: messages, methods or a provider |
| Provider | An `IOperationProvider`: lists operations, each a name and a method |
| Catalog | The operations of all providers |
| Gateway | A provider for an app with its own container |

AppHost sends each operation through the bus of `ABox.Messages`. The [core vocabulary](https://github.com/ABox-labs/core/blob/main/docs/vocabulary.md) defines the message, the handler, the bus, the installer and the bridge.

## Create an app

`Create(args)` makes the app, starts it and returns it. It is the last call of the builder. The app already runs, so it has no start function.

```csharp
return await AppBuilder.Create(args);                                          // no options

ShopApp app = new AppBuilder<ShopApp>().UseHost(new LocalHost()).Create();     // your App class and your host
```

- Without `UseHost`, `APPHOST_HOST` selects one of the hosts of the manifest. `UseHost` replaces only the host: the operations of the manifest stay.
- An app uses the manifest of the assembly of its `App` class and of the entry assembly. Two apps in one process do not share a manifest.
- `await` on the app gives the exit code.

## App

```csharp
public interface IApp {
    AppState State { get; }
    Task<int> Completion { get; }                                   // the exit code
    Task<IMessageResult> SendAsync(object message, CancellationToken ct = default);
    void RequestStop(int exitCode = 0);                             // returns immediately
    void Stop(int exitCode = 0);                                    // waits for the end
}
```

- `IApp` is the one interface for control of the app. Code inside and outside the app uses it.
- `IApp` is a service of the app, so a handler can get it. A host gets it at its start.
- Code inside the app and hosts call `RequestStop`. `Stop` waits for the stop, so only code outside the app calls it.
- The first stop request gives the exit code.
- `App` owns the container. It disposes the container on each host, as the last step of the stop.
- `OnStart` runs before the host opens its transport, and it can send. The state is `Starting` until the transport is open.
- The stop waits for each send that runs, for 30 seconds at most. Override `StopLimit` in the `App` class to change it. `Timeout.InfiniteTimeSpan` turns it off.
- At the limit, the app cancels the sends. They then have 5 seconds, or the limit if it is shorter, to end.
- A send that still runs after that stays behind: the app disposes the container, and `Completion` gives a `TimeoutException`.
- Only the web host starts `IHostedService`, because ASP.NET Core does it.
- Each function that controls the app goes on `IApp`, not on the host.

## Host

- The holder of an app does not know the host. The library does not know AppHost.
- A subclass has only its transport. It sends through its channel, and never calls a provider or the bus.
- The operation channel is an internal service in the container. A host and `App.SendAsync` use the same one.
- The channel opens a scope for each send, or uses the scope that the host gives, for example the scope of an HTTP request.
- A host can build the container when its platform requires it, as ASP.NET Core does. It never disposes the container.
- A process runs one host. An artifact can contain several, and `APPHOST_HOST` selects one.
- The selection does not guess. A missing or unknown name gives an error and exit code 2.
- The name of a host is its class name without `Host`.

## Operation

- The key is `group/name` in kebab case, or `name` for an operation with no group. The effect is `Read`, `Write` or `Delete`. Both are host-neutral, and each host maps them to its own form.
- The values are JSON from the transport to the parameter. The command line and the URL query have only text, so AppHost reads that text by the type of the parameter.
- Each full name has one target. Two operations with the same full name stop the start.
- A short name that several groups have gives the error `operation.ambiguous`.
- All values bind with the same serializer options.
- The manifest selects one discovery. Code can add operations to it.

## Result

- An exception of a handler gives the error `operation.failed`. It does not reach the transport.
- One map gives the exit code and the HTTP status of each error.
- On the console, a result can give its own exit code. [Operations](operations.md#exit-code) gives the rules.

## Composition

[`ABox.Composition`](https://github.com/ABox-labs/core/blob/main/src/Composition/Core/README.md) composes the app. AppHost has no composition logic of its own.

```text
host ─► installers ─► Configure of the root ─► manifest ─► defaults ─► container
```

- A library or an app registers its services in an `Installer`. An installer needs no AppHost reference. With the reference, it can also add operations.
- If the builder has no root, AppHost makes the default root. It detects the installers from the assembly of the `App` class, from the entry assembly and from the projects of the hosted app.
- The last registration of a service wins. Each default is a choice: the app can replace it or remove it.

The builder has two optional functions for the composition:

| Function | Replaces | Default |
|---|---|---|
| `UseRoot(root)` | The composition root: a `CompositionRoot`, or a class that the app derives from it | A root that detects all installers |
| `UseContainer(bridge)` | The container, on all hosts | `MicrosoftBridge` |

```csharp
return await new AppBuilder<ShopApp>()
    .UseRoot(new CompositionRoot()
        .Detect()                                                  // finds the installers
        .Without<DemoInstaller>()                                  // leaves an installer out
        .Configure(services => services.AddSingleton<Clock, FakeClock>())) // replaces a service
    .UseContainer(new AutofacBridge())
    .Create(args);
```

- A root of the app decides its own detection. AppHost adds only its services, the operations of the manifest and the defaults.
- `Detect()` reads a referenced project only if it has an installer. For the commands of another project, add `Detect(typeof(Order).Assembly)`.
- A root has no container. Only `UseContainer` of the builder selects one.
- A service can ask for `Scope` to make a child scope.

## Build

- The package `ABox.AppHost.Sdk` is an MSBuild SDK. It adds the packages of the hosts in the manifest. A normal package cannot do this, because restore ignores references that a package adds.
- The package `ABox.AppHost.Wrapper` is an MSBuild SDK for a library. The build of the library makes an app that references the library and uses `ABox.AppHost.Sdk`. The library gets no reference.
- A host can have a build file: the SDK, the properties and the build steps that its app needs. [Architecture](architecture.md#build-file-of-a-host) gives its form.
- The source generator finds the hosts and writes the registration and the composition as typed code. Nothing reads the manifest at run time.
- An app without the SDK can reference the host packages itself. The generator is the same.

## Namespace

The namespace is `ABox.AppHost`, the same as the package.

`Microsoft.Extensions.Hosting` also has a class `Host`, and a web project imports that namespace in each file. A custom host in such a file does not compile (`CS0104`). Put the `using` after the namespace line, or use an alias:

```csharp
namespace ABox.Vsa;

using ABox.AppHost;     // or, in place of it: using Host = ABox.AppHost.Host;

class VsaHost : Host { }
```

An app that uses only the builder has no conflict.

## Non-goals

- No architecture: no kernel, modules or rules. Reason: an architecture package adds them in the composition.
- No custom routes. Reason: the key is the one route rule.
- No connection to another message system. Reason: a provider calls it with one line for each operation.
- No UI. Reason: a UI is a client of a host.
- No two hosts in one process. Reason: two processes from one artifact cover the known cases.
