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
| Uses `ABox.Messages` | None | `Messages` |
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

AppHost reads the commands of the app, of each project that it references, and of each package that has an installer. With [your own root](model.md#composition), the root selects the assemblies.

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

An app that uses AppHost can name a class that implements `IOperationProvider`. In an installer and in `Configure` of the root, extensions of `IServiceCollection` add operations:

```csharp
public sealed class ShopInstaller: Installer {
    protected override void Install(IServiceCollection services) {
        services.AddProvider<ShopOperations>();
        services.Expose<Prices>("price");
        services.AddOperation("shop/open", () => true);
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

The name of a command is its key from the service `MessageKeys` of `ABox.Messages`. The default key is the last part of the namespace and the name of the type without `Command`. Use `[MessageKey]` to give the command a fixed name:

```csharp
public sealed record Buy(int Count): Command<Receipt>;          // Shop.Orders.Buy: orders/buy

[MessageKey("rally/ping")]
public sealed record Ping(string Player): Command<Pong>;        // rally/ping
```

To change the keys of all commands, derive from `MessageKeys` and register it: `services.AddSingleton<MessageKeys, ShopKeys>()`.

The name of a method is the method name without `Async`.

| Source | Group, the first match wins |
|---|---|
| Command | The part of the key before the `/` |
| Method | The group in the manifest, `[Operations("group")]`, none |
| Provider | The name that it gives: `stock/count` |

- Two operations with the same full name stop the start, and the error names both.
- If only one operation has a name, a call can leave out the group: `buy` finds `orders/buy`.

## Values

The values of an `Operation` are JSON from the transport to the binder. The pipe, MCP and web hosts read JSON. The command line and the URL query have only text, so `OperationText` reads that text by the type of the parameter:

| Parameter type | Text | JSON value |
|---|---|---|
| `string` | `[1]` | `"[1]"` |
| `int[]` | `[1]` | `[1]` |
| `int` | `2` | `"2"`; the binder reads the number |

The names of values are not case-sensitive, and the last value of a name wins. On the web host, a value of the body wins over the query. An empty body gives no values. A body that is not valid JSON gives 400.

## Exit code

The console host prints the result. The exit code comes from the outcome:

| Outcome | Exit code |
|---|---|
| The result has a public `int ExitCode` property, or implements `IExitCode` of `ABox.Messages` | The value of the property |
| Another result, also a plain `int` | 0 |
| An exception of the method or the handler | 1 |
| An unknown operation or a value that is not valid | 2 |
| A cancel by a signal, for example Ctrl+C | 130 |

A library needs no reference for its own exit code:

```csharp
public sealed record Report(IReadOnlyList<string> Findings) {
    public int ExitCode => Findings.Count == 0 ? 0 : 1;
}

public Task<Report> Validate(string path) { ... }
```

- The rule is the same for a method, a command and a provider.
- To report wrong input of the caller, return a result with `ExitCode` 2. Each exception gives 1, also `ArgumentException`.
- The other hosts give the property only as data.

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
services.AddTypeScan(new TypeScope([assembly], [rootNamespace], []));
services.Install<MessagesInstaller>().Install<SerializationInstaller>();
var inner = services.BuildServiceProvider();

// Program.cs
return await new AppBuilder<DefaultApp>()
    .UseRoot(new CompositionRoot().Configure(services => services.AddGateway(inner)))
    .Create(args);
```

```text
host → Operation → operation channel → gateway → serializer and bus of the app → handler
```

- The gateway reads `ISerializer` and `MessageCatalog` from the given service provider. It is a provider: it lists each handled command of that container.
- It sends these commands to the bus of the app container, in a new scope of that container.
- The default provider skips a command of the gateway. Each command has one owner.
- The AppHost bus never gets these commands. It gets only the other operations, for example an exposed method.
- Two commands with the same key in one container stop the start.
- The app owns its container: AppHost does not dispose it.
- The app container must have the type scan, the serializer and the bus. If not, `Create` stops with an error that names the missing service.

## Non-goals

- No custom routes (for example `users/{id}`). Reason: the key is the one route rule, and no app needs another one yet.
