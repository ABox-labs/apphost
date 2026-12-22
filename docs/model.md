# Domain model

AppHost gives any .NET app or library one entry point: select a host, compose the app, run it. This document defines the concepts and the rules between them. The code uses only these names.

```text
code outside the app ── IApp ──────┐
                                   ▼
transport ── host subclass ──► AppHost routing ──► strategy ──► bus ──► handler ──► library
                                                   (operation to message)
code inside the app ── IApp (send, request a stop)
```

## Concepts

| Concept | Meaning |
|---|---|
| `AppBuilder<TApp>` | Composes one app and runs it one time |
| `App`, `IApp` | The one handle of an app: lifecycle and send |
| `AppHost` | Hosting and routing; each subclass adds one transport |
| `LocalHost` | A host with no transport, for tests and shells |
| Wrapper | The app that the build of a library makes |
| Manifest | `apphost.json`: hosts and composition, read at build time |
| Composition | The services and operations of the app |
| `Operation` | A call from a transport: a name and JSON values |
| `OperationInfo` | Name, parameters, result and effect of an operation |
| Strategy | An `IOperationConverter`: gives operations, makes messages |
| Gateway | A strategy for an app with its own container |

These concepts come from the Messages library of the core repo:

| Concept | Meaning |
|---|---|
| Message | The typed input of a handler |
| Bus | Runs the stages and the handler of a message |
| Stage | Code around each handler: validation, before, after |
| `Result<T>` | A value or an `Error`, never both |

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
- The stop waits for each send that runs.
- Each function that controls the app goes on `IApp`, not on the host.

## Host

- The holder of an app does not know the host. The library does not know AppHost.
- `AppHost` owns the container, the scope of each send, and the routing. A subclass has only its transport.
- A subclass sends through its channel. It never calls a strategy or the bus.
- A process runs one host. An artifact can contain several, and `APPHOST_HOST` selects one.
- The selection does not guess. A missing or unknown name gives an error and exit code 2.
- The name of a host is its class name without `Host`.

## Operation

- The key is `group/name` in kebab case. The effect is `Read`, `Write` or `Delete`. Both are host-neutral, and each host maps them to its own form.
- The values are JSON from the transport to the parameter. The command line and the URL query have only text, so AppHost reads that text by the type of the parameter.
- Each operation and each message type has one owner. Two owners give the error `operation.ambiguous`.
- All strategies bind values with the same serializer options.

## Result

- An `Error` value always gives a failed result, also when `T` is `object`.
- An exception of a handler gives the error `operation.failed`. It does not reach the transport.
- One map gives the exit code and the HTTP status of each error.

## Composition

- The order is fixed: host, `App.Compose`, builder steps, defaults.
- Each default is a choice: the app can replace it or remove it.
- The library adds its own services: `Add<Name>(this IServiceCollection)`. The generated composition calls it. The library knows only the .NET interface.
- `WithContainer` selects the container for all hosts. It has two forms:

```csharp
builder.WithContainer(services => MakeProvider(services));
builder.WithContainer(new AutofacServiceProviderFactory(), autofac => { });   // the second argument is optional
```

- The bus can send an event to handlers in other scopes. The architecture selects those scopes. AppHost has no rule about events.

## Build

- The package `ABox.AppHost.Sdk` is an MSBuild SDK. It adds the packages of the hosts in the manifest. A normal package cannot do this, because restore ignores references that a package adds.
- The package `ABox.AppHost.Wrapper` is an MSBuild SDK for a library. The build of the library makes an app that references the library and uses `ABox.AppHost.Sdk`. The library gets no reference.
- The source generator finds the hosts and writes the registration and the composition as typed code. Nothing reads the manifest at run time.
- An app without the SDK can reference the host packages itself. The generator is the same.

## Namespace

The namespace is `ABox.AppHost`, the same as the package. In `ABox.*` code, put the `using` after the namespace line. Above that line, `AppHost` means the namespace, and the code does not compile (`CS0118`).

```csharp
namespace ABox.Vsa;

using ABox.AppHost;

class VsaHost : AppHost { }
```

## Non-goals

- No architecture: no kernel, modules or rules. Reason: an architecture package adds them in the composition.
- No custom routes. Reason: the key is the one route rule.
- No UI. Reason: a UI is a client of a host.
- No two hosts in one process. Reason: two processes from one artifact cover the known cases.
