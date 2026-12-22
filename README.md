# AppHost

A host-agnostic entry point for .NET apps and libraries. Select a host (console, pipe, web, MCP, or local in code), bind the operations, and run. The library does not change.

- [Domain model](docs/model.md): the concepts and their rules
- [Operations](docs/operations.md): how a library, a descriptor or a command becomes an operation

## Use

An app is one project: a manifest and one line of code.

```json
{
  "hosts": ["Console", "Web"],
  "expose": { "calc": "Calculator.Core.Calculator" }
}
```

```csharp
using ABox.AppHost;

return await AppBuilder.Create(args).Run();
```

Each public method of an exposed type is an operation. The same artifact runs on each host of the manifest:

```bash
APPHOST_HOST=console dotnet Calculator.dll calc add --a 2 --b 3     # 5
APPHOST_HOST=web dotnet Calculator.dll --urls http://localhost:5080 # POST /api/calc/add
```

| Level | You write | Sample |
|---|---|---|
| Default | The manifest and one line | `samples/Calculator/Default` |
| Minimal | The same, plus one change to the builder | `samples/Calculator/Minimal` |
| Full | Your `App` class, descriptors and stages | `samples/Calculator/Full` |

A shell or a test holds the app in code, with no transport:

```csharp
var app = AppBuilder<CalculatorApp>.WithHost(new LocalHost()).Run();
var sum = await app.SendAsync(Operation.Of("calc/add", ("a", 2), ("b", 3)));
app.Stop();
```

## Manifest

The source generator reads `apphost.json` and writes typed code. Nothing reads the file at run time.

| Key | Meaning |
|---|---|
| `hosts` | The hosts of the artifact. Without it: each referenced host |
| `expose` | Group name and type: each public method is an operation |
| `descriptors` | Classes that describe operations in code |
| `services` | Types to add as singletons |
| `scan` | Assemblies with commands, handlers and stages |

If the artifact has several hosts, `APPHOST_HOST` selects the host to start. If the name is missing or unknown, the app writes the names and exits with code 2.

## Packages

| Package | Contains |
|---|---|
| `ABox.AppHost` | App builder, lifecycle, routing, `LocalHost`, source generator |
| `ABox.AppHost.Console` | One operation from the command line |
| `ABox.AppHost.Pipe` | JSON lines on the standard input and output |
| `ABox.AppHost.Web` | One HTTP endpoint for each operation |
| `ABox.AppHost.Mcp` | One MCP tool for each operation |

An app references the package of each host in its manifest. Each merge to `main` publishes a preview to GitHub Packages: `https://nuget.pkg.github.com/abox-labs/index.json`.

## Build and test

1. Install the .NET 10 SDK.
2. Put a GitHub token with the `read:packages` scope in `GITHUB_TOKEN`. The core libraries come from GitHub Packages.
3. Run the tests: `dotnet test --solution ABox.AppHost.slnx`.
4. Pack AppHost and run an app that uses only the packages: `tests/Packages/check.sh`.
