# Operations

An operation is a call that each host can make by name: `calc/add` on the console, `POST /api/calc/add` on the web, the MCP tool `calc_add`. The manifest selects one discovery, which tells AppHost where the operations are.

```text
discovery ─► catalog of operations ◄─ operations that the code adds
                 ▲
host ─► Operation (name, JSON values) ─► message ─► bus ─► handler or method
```

AppHost sends each operation on the bus of `ABox.Messages`, and a method goes as the message `OperationCall`. How the bus runs a message is in the [core repository](https://github.com/ABox-labs/core).

## Select the discovery

| Your library | `discovery` | Sample in `samples/Cases` |
|---|---|---|
| Uses `ABox.Messages` | None, or `groupRoot` | `Messages` |
| Plain classes | `methods` | `MethodList` |
| Lists its operations in code | `provider` | `Provider` |
| Uses AppHost, manifest for hosts | None | `CodeWithHosts` |
| Uses AppHost, no manifest | None | `CodeOnly` |

The first three libraries have no reference to AppHost. `methods` and `provider` turn off the discovery of commands.

## Hosted app

`hostedApp` is the folder of the app project, from the folder of the manifest. The SDK `ABox.AppHost.Sdk` adds the reference to that project.

```text
Shop/apphost.json                           the package ABox.AppHost.Wrapper makes the host project
Shop.Host/apphost.json  "../Shop"           your own host project
```

AppHost reads the commands of the app, of each project that it references, and of each package that has an installer. In code, `Detect(assembly)` adds an assembly.

## Methods

An entry names a type or one method. A type gives each of its public methods.

```json
{ "methods": { "calc": "Shop.Calculator", "price": ["Shop.Prices.Total", "Shop.Prices.Discount"] } }
```

- A list in place of the object gives operations with no group: `"methods": ["Shop.Prices.Total"]`.
- If a type has `[Operation]` methods, only those are operations, with the name, description and effect of the attribute.
- A method with an overload is an error of the build (`APPHOST008`).
- The type is a singleton, unless an installer registers it.

## Provider

The manifest names a static method that returns only .NET types, so the library does not know AppHost. A wrong signature is an error of the build (`APPHOST009`).

```csharp
public static IReadOnlyDictionary<string, Delegate> All() => new Dictionary<string, Delegate> {
    ["stock/count"] = (Stock stock, string item) => stock.Count(item),
    ["orders/place"] = (string item, int count) => Mediator.Handle(new PlaceOrder(item, count)),   // another message system
};
```

A parameter of a service type comes from the scope, a `CancellationToken` is the cancel of the call, and each other parameter is an operation value.

An app that uses AppHost can name a class that implements `IOperationProvider`. In an installer, `App.Compose` and `Configure`, the context adds operations:

```csharp
public sealed class ShopInstaller: Installer {
    protected override void Install(InstallContext context) {
        context.AddProvider<ShopOperations>();
        context.Expose<Prices>("price");
        context.AddOperation("shop/open", () => true);
    }
}
```

## Commands

The command type is the one definition for all hosts and for the local send:

```csharp
[Description("Answers with pong and the name.")]
public sealed record Ping(string Name): Command<Pong>;
public sealed record Pong(string Text);

public sealed class PingHandler: Handler<Ping, Pong> { ... }
```

- **Discovery:** each `ICommand` type of the hosted app that has a handler is an operation. In code, `WithoutMessageIntegration()` turns this off.
- **Effect:** the `Effect` of the command (`Read`, `Write`, `Delete`). Without an override, the command writes.
- **Local send:** `Result<Pong> pong = await app.SendAsync(new Ping("ann"))`. The result is typed from `Command<Pong>`.

## Name and group

The name is the method name without `Async`, or the command name without `Command`. An override of `Key` on a command gives the full name, group included.

| Source | Group, the first match wins |
|---|---|
| Method | The group in the manifest, `[Operations("group")]`, none |
| Provider | The name that it gives: `stock/count` |
| Command | The `Key` that it overrides, the first part below `groupRoot`, none |

```text
"groupRoot": "PingPong.Features"
PingPong.Features.Rally.Slices.Ping.Ping  ─► rally/ping
```

Two operations with the same full name stop the start, and the error names both.

A command also has a key in `ABox.Messages`: the last part of its namespace and its name, for example `ping/ping`. `groupRoot` changes only the name of the operation, not this key. Two commands with the same key stop the start, also if their groups differ. Then override `Key` in one of them.

## Values

The values of an `Operation` are JSON from the transport to the binder. The pipe, MCP and web hosts read JSON. The command line and the URL query have only text, so `OperationText` reads that text by the type of the parameter:

| Parameter type | Text | JSON value |
|---|---|---|
| `string` | `[1]` | `"[1]"` |
| `int[]` | `[1]` | `[1]` |
| `int` | `2` | `"2"`; the binder reads the number |

The names of values are not case-sensitive, and the last value of a name wins. On the web host, a value of the body wins over the query. An empty body gives no values. A body that is not valid JSON gives 400.

## Key and effect on each host

The key and the effect are host-neutral. Each host maps them to its own form:

| Host | Key `calc/add` | Effect |
|---|---|---|
| Web | `/api/calc/add` | `Read` is GET, `Write` is POST, `Delete` is DELETE; another method gives 405 |
| MCP | tool `calc_add` | `Read` sets `readOnlyHint`, `Delete` sets `destructiveHint` |
| Console | `calc add` | none |
| Pipe | `"operation": "calc/add"` | none |

## An app with its own container

A VSA app can compose in the AppHost container (one container, one bus). It can also keep its own container and ignore the host. For that case, the plumbing stays in AppHost: the app gives only its service provider.

```csharp
// The app container: the shared libraries only, no AppHost code
services.AddSerializer(new TypesOf(new TypeScope([assembly], [rootNamespace], [])));
services.AddBus();
var inner = services.BuildServiceProvider();

// Program.cs
return await AppBuilder.Create(args).Configure(context => context.AddGateway(inner)).Run();
```

```text
host → Operation → operation channel → gateway → serializer and bus of the app → handler
```

- The gateway reads `ISerializer`, `MessageCatalog` and `SetupDiagnostics` from the given service provider. It is a provider: it lists each handled command of that container.
- It sends these commands to the bus of the app container, in a new scope of that container.
- The default provider skips a command of the gateway. Each command has one owner.
- The AppHost bus never gets these commands. It gets only the other operations, for example an exposed method.
- At the start, AppHost runs the checks of the bus of each container (`SetupDiagnostics.Check`).
- The app owns its container: AppHost does not dispose it.
- The app container must have the type scan, the serializer and the bus. If not, `Run` stops with an error that names the missing service.

## Non-goals

- No custom routes (for example `users/{id}`). Reason: the key is the one route rule, and no app needs another one yet.
