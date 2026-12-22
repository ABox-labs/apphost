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
// - the composition: "descriptors", "scan" and "expose", as typed calls;
// - the services: the Add<Name>() method of the app and of each library that the manifest names (see SetupOf).
// A new host needs no change here: it is a subclass of AppHost.
[Generator(LanguageNames.CSharp)]
public sealed class AppHostGenerator : IIncrementalGenerator {
    const string ManifestName = "apphost.json";
    const string HostBase = "ABox.AppHost.AppHost";
    const string ServicesType = "Microsoft.Extensions.DependencyInjection.IServiceCollection";

    static readonly DiagnosticDescriptor NotValid = Rule("APPHOST001", "The manifest is not valid", "{0}: {1}");
    static readonly DiagnosticDescriptor NoHost = Rule("APPHOST002", "A host is not referenced",
        "The host '{0}' in {1} is not in a referenced assembly. The referenced hosts are: {2}.");
    static readonly DiagnosticDescriptor NoType = Rule("APPHOST003", "A type is not found", "The type '{0}' in \"{1}\" of {2} is not found.");
    static readonly DiagnosticDescriptor SameName = Rule("APPHOST005", "Two hosts have the same name",
        "Two host classes have the name '{0}': {1}. Rename one of them.");
    static readonly DiagnosticDescriptor NoConstructor = Rule("APPHOST006", "A host has no public constructor without required parameters",
        "The host {0} needs a public constructor with no required parameter. Each public, concrete AppHost subclass is a host; it reads its command line in Configure(string[] args).");
    static readonly DiagnosticDescriptor NoHosts = Rule("APPHOST004", "No host",
        "{0} selects no host. Reference a host project or package, for example ABox.AppHost.Console.");

    static readonly DiagnosticDescriptor SameSetup = Rule("APPHOST007", "A library has two methods for its services",
        "The library {0} has more than one method {1}(this IServiceCollection): {2}. Keep one of them.");

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var manifests = context.AdditionalTextsProvider
            .Where(file => string.Equals(Path.GetFileName(file.Path), ManifestName, StringComparison.OrdinalIgnoreCase))
            .Select((file, ct) => (file.Path, Text: file.GetText(ct)?.ToString() ?? ""))
            .Collect();
        // The build property AppHostTargets (for example -p:AppHostTargets=Console at publish) wins over "hosts".
        // The build gives it as AppHostTargetList, with commas: a semicolon starts a comment in .editorconfig.
        // AppHostLibrary is the library of a generated wrapper. The composition scans it, as an entry of "scan".
        var properties = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            (Targets: Property(options.GlobalOptions, "AppHostTargetList"), Library: Property(options.GlobalOptions, "AppHostLibrary")));
        context.RegisterSourceOutput(manifests.Combine(properties).Combine(context.CompilationProvider), (output, input) => {
            var ((files, build), compilation) = input;
            if (files.Length > 0) Write(output, files[0].Path, files[0].Text, build.Targets, build.Library, compilation);
        });
    }

    static string Property(AnalyzerConfigOptions options, string name) =>
        options.TryGetValue("build_property." + name, out var value) ? value : "";

    static void Write(SourceProductionContext output, string path, string text, string targets, string library, Compilation compilation) {
        Manifest manifest;
        try {
            manifest = Manifest.Read(text);
        } catch (FormatException e) {
            output.ReportDiagnostic(Diagnostic.Create(NotValid, Location.None, path, e.Message));
            return;
        }
        var listed = targets.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(name => name.Trim()).ToList();
        var hosts = SelectHosts(output, path, listed.Count > 0 ? listed : manifest.Hosts, ReferencedHosts(output, compilation));
        var compose = new List<string>();
        var libraries = new List<IAssemblySymbol> { compilation.Assembly };
        foreach (var name in manifest.Descriptors) {
            if (Type(output, compilation, name, "descriptors", path) is { } type) {
                libraries.Add(type.ContainingAssembly);
                compose.Add($"app.AddDescriptor<{Display(type)}>();");
            }
        }
        foreach (var name in library.Length == 0 ? manifest.Scan : manifest.Scan.Append(library).Distinct()) {
            libraries.AddRange(compilation.SourceModule.ReferencedAssemblySymbols.Where(assembly => assembly.Name == name));
            compose.Add($"app.ScanTypes(global::System.Reflection.Assembly.Load({Literal(name)}));");
        }
        foreach (var pair in manifest.Expose) {
            if (Type(output, compilation, pair.Value, "expose", path) is { } type) {
                libraries.Add(type.ContainingAssembly);
                compose.Add($"app.Expose<{Display(type)}>({Literal(pair.Key)});");
            }
        }
        // The services come first: Expose adds its type only if the library did not.
        compose.InsertRange(0, libraries.Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default)
            .Select(assembly => SetupOf(output, compilation, assembly))
            .OfType<IMethodSymbol>()
            .Select(setup => $"{Display(setup.ContainingType)}.{setup.Name}(app.Services);"));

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

    // The method that adds the services of a library: Add<Name>(this IServiceCollection), where <Name> is the assembly
    // name without the characters that a C# name does not permit: Calculator.Core has AddCalculatorCore. The library
    // knows only the .NET interface. Without the method, the library has no services to add.
    static IMethodSymbol? SetupOf(SourceProductionContext output, Compilation compilation, IAssemblySymbol library) {
        var name = "Add" + new string(library.Name.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());
        var setups = Types(library.GlobalNamespace)
            .Where(type => type.IsStatic && compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
            .SelectMany(type => type.GetMembers(name).OfType<IMethodSymbol>())
            .Where(method => method is { IsExtensionMethod: true, IsGenericMethod: false, Parameters.Length: 1 }
                && method.Parameters[0].Type.ToDisplayString() == ServicesType
                && compilation.IsSymbolAccessibleWithin(method, compilation.Assembly))
            .ToList();
        if (setups.Count > 1) {
            output.ReportDiagnostic(Diagnostic.Create(SameSetup, Location.None, library.Name, name,
                string.Join(", ", setups.Select(setup => setup.ContainingType.ToDisplayString()))));
        }
        return setups.FirstOrDefault();
    }

    static string Display(INamedTypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    static INamedTypeSymbol? Type(SourceProductionContext output, Compilation compilation, string name, string section, string path) {
        if (compilation.GetTypeByMetadataName(name.Trim()) is { } type) return type;
        output.ReportDiagnostic(Diagnostic.Create(NoType, Location.None, name, section, path));
        return null;
    }

    static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    static DiagnosticDescriptor Rule(string id, string title, string message) =>
        new(id, title, message, "ABox.AppHost", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
