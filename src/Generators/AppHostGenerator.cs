using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ABox.AppHost.Generators;

// Writes AppHostRegistration.g.cs for a project with apphost.json:
// - the hosts: each public, concrete AppHost subclass in the referenced host assemblies, filtered by "hosts";
// - the services: the call of the "setup" method;
// - the composition: the discovery and the type scan, as typed calls.
// A new host needs no change here: it is a subclass of AppHost.
[Generator(LanguageNames.CSharp)]
public sealed class AppHostGenerator : IIncrementalGenerator {
    const string ManifestName = "apphost.json";
    const string HostBase = "ABox.AppHost.AppHost";
    const string ServicesType = "Microsoft.Extensions.DependencyInjection.IServiceCollection";

    const string ProviderResult = "System.Collections.Generic.IReadOnlyDictionary<string, System.Delegate>";

    static readonly DiagnosticDescriptor NotValid = Rule("APPHOST001", "The manifest is not valid", "{0}: {1}");
    static readonly DiagnosticDescriptor NoHost = Rule("APPHOST002", "A host is not referenced",
        "The host '{0}' in {1} is not in a referenced assembly. The referenced hosts are: {2}.");
    static readonly DiagnosticDescriptor SameName = Rule("APPHOST005", "Two hosts have the same name",
        "Two host classes have the name '{0}': {1}. Rename one of them.");
    static readonly DiagnosticDescriptor NoConstructor = Rule("APPHOST006", "A host has no public constructor without required parameters",
        "The host {0} needs a public constructor with no required parameter. Each public, concrete AppHost subclass is a host; it reads its command line in Configure(string[] args).");
    static readonly DiagnosticDescriptor NoHosts = Rule("APPHOST004", "No host",
        "{0} selects no host. Reference a host project or package, for example ABox.AppHost.Console.");

    static readonly DiagnosticDescriptor NoSetup = Rule("APPHOST007", "The setup method is not found",
        "The setup '{0}' of {1} is not found. Give the full name of a static method with one parameter, IServiceCollection, for example Shop.Setup.AddShop.");

    static readonly DiagnosticDescriptor NoTarget = Rule("APPHOST008", "An operation is not found",
        "The operation '{0}' of {1} is not found. Give the full name of a type, or of one public method that has no overload, for example Shop.Orders.Place.");
    static readonly DiagnosticDescriptor NoProvider = Rule("APPHOST009", "The provider is not valid",
        "The provider '{0}' of {1} is not valid. Give the full name of a class that implements ABox.AppHost.IOperationProvider, or of a static method: IReadOnlyDictionary<string, Delegate> Name().");

    static readonly DiagnosticDescriptor NoHostedApp = Rule("APPHOST010", "The hosted app needs the SDK",
        "Nothing reads \"hostedApp\" of {0}. Use the MSBuild SDK ABox.AppHost.Sdk, or remove the key and reference the project of the app.");

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var manifests = context.AdditionalTextsProvider
            .Where(file => string.Equals(Path.GetFileName(file.Path), ManifestName, StringComparison.OrdinalIgnoreCase))
            .Select((file, ct) => (file.Path, Text: file.GetText(ct)?.ToString() ?? ""))
            .Collect();
        // The build property AppHostTargets (for example -p:AppHostTargets=Console at publish) wins over "hosts".
        // The build gives it as AppHostTargetList, with commas: a semicolon starts a comment in .editorconfig.
        // AppHostProjects has the assemblies of the referenced projects: the type scan reads the app and these projects.
        // AppHostHostedApp is the project of "hostedApp", if the SDK read that key.
        var properties = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            (Targets: Property(options.GlobalOptions, "AppHostTargetList"), Projects: Property(options.GlobalOptions, "AppHostProjects"), HostedApp: Property(options.GlobalOptions, "AppHostHostedApp")));
        context.RegisterSourceOutput(manifests.Combine(properties).Combine(context.CompilationProvider), (output, input) => {
            var ((files, build), compilation) = input;
            if (files.Length > 0) Write(output, files[0].Path, files[0].Text, build.Targets, build.Projects, build.HostedApp, compilation);
        });
    }

    static string Property(AnalyzerConfigOptions options, string name) =>
        options.TryGetValue("build_property." + name, out var value) ? value : "";

    static void Write(SourceProductionContext output, string path, string text, string targets, string projects, string hostedApp, Compilation compilation) {
        Manifest manifest;
        try {
            manifest = Manifest.Read(text);
        } catch (FormatException e) {
            output.ReportDiagnostic(Diagnostic.Create(NotValid, Location.None, path, e.Message));
            return;
        }
        if (manifest.HostedApp is not null && hostedApp.Length == 0) output.ReportDiagnostic(Diagnostic.Create(NoHostedApp, Location.None, path));
        var listed = Names(targets);
        var hosts = SelectHosts(output, path, listed.Count > 0 ? listed : manifest.Hosts, ReferencedHosts(output, compilation));
        var compose = new List<string>();
        // The services come first: a method adds its type only if the setup did not.
        if (manifest.Setup is { } setup && SetupCall(output, compilation, setup, path) is { } call) compose.Add(call);
        switch (manifest.Discovery) {
            case Discovery.Messages { GroupRoot: { } root }:
                compose.Add($"app.UseGroupRoot({Literal(root)});");
                break;
            case Discovery.Methods methods:
                compose.Add("app.WithoutMessageIntegration();");
                foreach (var (group, target) in methods.Entries) {
                    if (ExposeCall(output, compilation, group, target, path) is { } expose) compose.Add(expose);
                }
                break;
            case Discovery.Provider provider:
                compose.Add("app.WithoutMessageIntegration();");
                if (ProviderCall(output, compilation, provider.Name, path) is { } use) compose.Add(use);
                break;
        }
        // The handlers and the stages of the app: this assembly and the referenced projects, but not AppHost itself.
        var scanned = Names(projects).Where(name => name != "ABox.AppHost" && !name.StartsWith("ABox.AppHost.", StringComparison.Ordinal)).ToList();
        if (scanned.Count > 0) {
            compose.Add("app.ScanTypes(typeof(AppHostRegistration).Assembly);");
            compose.AddRange(scanned.Select(name => $"app.ScanTypes(global::System.Reflection.Assembly.Load({Literal(name)}));"));
        }

        var code = new StringBuilder()
            .AppendLine("// <auto-generated/> Written by ABox.AppHost.Generators from apphost.json.")
            .AppendLine("#pragma warning disable CA2255")
            .AppendLine("file static class AppHostRegistration {")
            .AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("    internal static void Register() {");
        foreach (var host in hosts) {
            code.AppendLine($"        global::ABox.AppHost.AppBuilder.Register(new global::ABox.AppHost.HostOption({Literal(host.Name)}, () => new {host.Type}()));");
        }
        if (compose.Count > 0) {
            code.AppendLine("        global::ABox.AppHost.AppBuilder.AddComposition(static app => {");
            foreach (var line in compose) code.AppendLine("            " + line);
            code.AppendLine("        });");
        }
        code.AppendLine("    }").AppendLine("}");
        output.AddSource("AppHostRegistration.g.cs", SourceText.From(code.ToString(), Encoding.UTF8));
    }

    // Each host in the referenced host assemblies (the assemblies that reference ABox.AppHost): each public, concrete
    // subclass of ABox.AppHost.AppHost. Its name is the class name without "Host": WebHost is "Web".
    // A host must have a public constructor with no required parameter. C# cannot require a constructor in a
    // subclass, so a host without it is a build error (APPHOST006), not a host that is left out.
    // The core assembly is not read: LocalHost is for code that holds the app, not for a deploy.
    static List<(string Name, string Type)> ReferencedHosts(SourceProductionContext output, Compilation compilation) {
        var result = new List<(string, string)>();
        var baseType = compilation.GetTypeByMetadataName(HostBase);
        if (baseType is null) return result;
        var core = baseType.ContainingAssembly;
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols) {
            if (!assembly.Modules.Any(module => module.ReferencedAssemblySymbols.Any(reference => SymbolEqualityComparer.Default.Equals(reference, core)))) {
                continue;
            }
            foreach (var type in Types(assembly.GlobalNamespace).Where(type => IsHost(type, baseType))) {
                var display = Display(type);
                if (!HasDefaultConstructor(type)) {
                    output.ReportDiagnostic(Diagnostic.Create(NoConstructor, Location.None, display));
                    continue;
                }
                var name = type.Name.EndsWith("Host", StringComparison.Ordinal) && type.Name.Length > 4 ? type.Name.Substring(0, type.Name.Length - 4) : type.Name;
                result.Add((name, display));
            }
        }
        return result.OrderBy(host => host.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static bool IsHost(INamedTypeSymbol type, INamedTypeSymbol baseType) {
        if (type.IsAbstract || type.IsGenericType || type.DeclaredAccessibility != Accessibility.Public || type.ContainingType is not null) return false;
        for (var current = type.BaseType; current is not null; current = current.BaseType) {
            if (SymbolEqualityComparer.Default.Equals(current, baseType)) return true;
        }
        return false;
    }

    // A public constructor with no required parameter: the generator writes new T().
    static bool HasDefaultConstructor(INamedTypeSymbol type) => type.InstanceConstructors.Any(constructor =>
        constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.All(parameter => parameter.IsOptional));

    static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) {
        foreach (var type in space.GetTypeMembers()) yield return type;
        foreach (var inner in space.GetNamespaceMembers()) {
            foreach (var type in Types(inner)) yield return type;
        }
    }

    // No list: each referenced host. Else the listed hosts, in the order of the list.
    static List<(string Name, string Type)> SelectHosts(SourceProductionContext output, string path, IReadOnlyList<string>? listed, List<(string Name, string Type)> referenced) {
        foreach (var group in referenced.GroupBy(host => host.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1)) {
            output.ReportDiagnostic(Diagnostic.Create(SameName, Location.None, group.Key, string.Join(", ", group.Select(host => host.Type))));
        }
        var names = string.Join(", ", referenced.Select(host => host.Name));
        var result = new List<(string, string)>();
        if (listed is null) {
            result.AddRange(referenced);
        } else {
            foreach (var name in listed) {
                var found = referenced.FirstOrDefault(host => string.Equals(host.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found.Name is null) {
                    output.ReportDiagnostic(Diagnostic.Create(NoHost, Location.None, name, path, names.Length == 0 ? "none" : names));
                } else {
                    result.Add(found);
                }
            }
        }
        if (result.Count == 0 && referenced.Count == 0) output.ReportDiagnostic(Diagnostic.Create(NoHosts, Location.None, path));
        return result;
    }

    // The call of the "setup" method: a static method with one parameter, IServiceCollection. The library knows only
    // the .NET interface.
    static string? SetupCall(SourceProductionContext output, Compilation compilation, string setup, string path) {
        var method = Methods(compilation, setup).FirstOrDefault(m => m is { IsStatic: true, IsGenericMethod: false, Parameters.Length: 1 }
            && m.Parameters[0].Type.ToDisplayString() == ServicesType);
        if (method is null) {
            output.ReportDiagnostic(Diagnostic.Create(NoSetup, Location.None, setup, path));
            return null;
        }
        return $"{Display(method.ContainingType)}.{method.Name}(app.Services);";
    }

    // An entry of "methods": a type gives all its operations, and a method gives one.
    static string? ExposeCall(SourceProductionContext output, Compilation compilation, string? group, string target, string path) {
        var groupText = group is null ? "null" : Literal(group);
        if (compilation.GetTypeByMetadataName(target.Trim()) is { } type) return $"app.Expose(typeof({Display(type)}), {groupText});";
        var methods = Methods(compilation, target).Where(method => method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public }).ToList();
        if (methods.Count == 1) return $"app.Expose(typeof({Display(methods[0].ContainingType)}), {groupText}, {Literal(methods[0].Name)});";
        output.ReportDiagnostic(Diagnostic.Create(NoTarget, Location.None, target, path));
        return null;
    }

    // The provider: a class that implements the interface of AppHost, or a static method with only .NET types.
    // The signature of the method is the contract of a library that does not know AppHost.
    static string? ProviderCall(SourceProductionContext output, Compilation compilation, string name, string path) {
        if (compilation.GetTypeByMetadataName(name.Trim()) is { TypeKind: TypeKind.Class, IsAbstract: false } type
            && type.AllInterfaces.Any(i => i.ToDisplayString() == "ABox.AppHost.IOperationProvider")) {
            return $"app.AddProvider<{Display(type)}>();";
        }
        if (Methods(compilation, name).FirstOrDefault(m => m is { IsStatic: true, IsGenericMethod: false, Parameters.Length: 0 }
            && m.ReturnType.ToDisplayString() == ProviderResult) is { } method) {
            return $"app.AddProvider({Display(method.ContainingType)}.{method.Name});";
        }
        output.ReportDiagnostic(Diagnostic.Create(NoProvider, Location.None, name, path));
        return null;
    }

    static List<string> Names(string list) =>
        [.. list.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(name => name.Trim()).Distinct()];

    // The methods with the full name "Namespace.Type.Method" that the app can call.
    static IEnumerable<IMethodSymbol> Methods(Compilation compilation, string fullName) {
        var name = fullName.Trim();
        var dot = name.LastIndexOf('.');
        return dot <= 0 || compilation.GetTypeByMetadataName(name.Substring(0, dot)) is not { } type ? []
            : type.GetMembers(name.Substring(dot + 1)).OfType<IMethodSymbol>().Where(m => compilation.IsSymbolAccessibleWithin(m, compilation.Assembly));
    }

    static string Display(INamedTypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    static DiagnosticDescriptor Rule(string id, string title, string message) =>
        new(id, title, message, "ABox.AppHost", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
