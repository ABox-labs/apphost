# AppHost

A host-agnostic entry point for .NET apps and libraries. Select a host (console, pipe, web, MCP, or local in code), bind the operations, and run. The library does not change.

- [Domain model](docs/model.md): the concepts and their rules
- [Operations](docs/operations.md): how a method or a command becomes an operation

## Use

An app is one project: a project file, a manifest and one line of code. The SDK adds the packages of the hosts in the manifest. Replace `<version>` with the latest version on [nuget.org](https://www.nuget.org/packages/ABox.AppHost.Sdk).

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Sdk Name="ABox.AppHost.Sdk" Version="<version>" />
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>
```

```json
{
  "hosts": ["Console", "Web"],
  "discovery": { "methods": { "calc": "Calculator.Core.Calculator" } }
}
```

```csharp
using ABox.AppHost;

return await AppBuilder.Create(args);
```

Each public method of the type is an operation. The same artifact runs on each host of the manifest:

```bash
APPHOST_HOST=console dotnet Calculator.dll calc add --a 2 --b 3     # 5
APPHOST_HOST=web dotnet Calculator.dll --urls http://localhost:5080 # POST /api/calc/add
```

| Level | You write | Sample |
|---|---|---|
| Default | The manifest and one line | `samples/Calculator/Default` |
| Minimal | The same, plus your own composition root | `samples/Calculator/Minimal` |
| Full | Your `App` class, an installer, a provider and a log of each call | `samples/Calculator/Full` |

`samples/Cases` has one small sample for each discovery. [Operations](docs/operations.md) shows which one to use.

## Wrap a library

A library can stay free of AppHost. Add the SDK `ABox.AppHost.Wrapper` and an `apphost.json` to its project:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Sdk Name="ABox.AppHost.Wrapper" Version="<version>" />
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>
```

The build of the library writes an app project in `obj/host/` and builds it. The library gets no reference to AppHost. Run it from the library project:

```bash
APPHOST_HOST=console dotnet run --project Calculator -- calc add --a 2 --b 3
```

The app uses `net10.0`. To change it, set `AppHostWrapperFramework`. If the library has several target frameworks, add `--framework` to `dotnet run`.

### SDK and build files of the app

The wrapper gives the app the SDK that its hosts need, for example `Microsoft.NET.Sdk.Web` for `Web`. The library or a package can also add a build file to the app. `Host` limits the file to an app that has this host:

```xml
<ItemGroup>
  <AppHostBuildFile Include="Assets.targets" Host="Web" />
</ItemGroup>
```

An app with interactive Blazor views needs such a file. If not, `/_framework/blazor.web.js` gives 404:

```xml
<Project>
  <PropertyGroup>
    <RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>
  </PropertyGroup>
</Project>
```

If you write the app project yourself, select its SDK and set its properties there. [Architecture](docs/architecture.md#build-file-of-a-host) shows the build file of a host.

## Run in code

A shell or a test holds the app in code, with no transport:

```csharp
var app = new AppBuilder<CalculatorApp>().UseHost(new LocalHost()).Create();
var sum = await app.SendAsync(Operation.Of("calc/add", ("a", 2), ("b", 3)));
app.Stop();
```

## Manifest

The SDK reads the `hosts` list and adds the packages. The source generator reads the full file and writes typed code. Nothing reads the file at run time.

| Key | Meaning |
|---|---|
| `hostedApp` | The folder of the app project. Without it: the folder of the manifest |
| `hosts` | The hosts of the artifact. Without it: each host that the project references |
| `discovery` | How AppHost finds the operations. Without it: the commands of `ABox.Messages` |

`discovery` has one key at most:

```json
{ "discovery": { "methods": { "price": ["Shop.Prices.Total"] } } }
{ "discovery": { "provider": "Shop.Operations.All" } }
```

## Register services

A library or an app registers its services in an installer of [`ABox.Composition`](https://www.nuget.org/packages/ABox.Composition). The library needs no AppHost reference:

```csharp
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

public sealed class CalculatorInstaller: Installer {
    protected override void Install(IServiceCollection services) => services.AddSingleton<Tape>();
}
```

AppHost detects each installer, so the app has no call to it. [Domain model](docs/model.md#composition) gives the order, and how to use your own composition root.

## Select a host

If the artifact has several hosts, `APPHOST_HOST` selects the host to start. If the name is missing or unknown, the app writes the names and exits with code 2.

To put only one host in an artifact, override the list: `dotnet publish -p:AppHostTargets=Console`.

## Packages

| Package | Contains |
|---|---|
| `ABox.AppHost.Sdk` | MSBuild SDK: adds the packages of the manifest |
| `ABox.AppHost.Wrapper` | MSBuild SDK: makes the app of a library |
| `ABox.AppHost` | App builder, lifecycle, operation channel, `LocalHost`, source generator |
| `ABox.AppHost.Console` | One operation from the command line |
| `ABox.AppHost.Pipe` | JSON lines on the standard input and output |
| `ABox.AppHost.Web` | One HTTP endpoint for each operation |
| `ABox.AppHost.Mcp` | One MCP tool for each operation |

An app without the SDK references the package of each host itself. If you write a host of your own, reference its project or package, and add its name to `hosts`.

## Get the packages

All packages have the same version. [nuget.org](https://www.nuget.org/packages/ABox.AppHost) has the releases from `main` and the previews from `dev`. To use a preview, give its full version.

## Build and test

1. Install the .NET 10 SDK.
2. Run the tests: `dotnet test --solution ABox.AppHost.slnx`.
3. Pack AppHost and run an app that uses only the packages: `tests/Packages/check.sh`.

## Change the code

Start with [AGENTS.md](AGENTS.md). It is the index of the guides in `docs/`.
