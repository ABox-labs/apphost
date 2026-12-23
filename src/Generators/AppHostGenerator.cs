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

[Generator(LanguageNames.CSharp)]
public sealed class AppHostGenerator: IIncrementalGenerator
{
    private const string ManifestName = "apphost.json";
    private const string HostBase = "ABox.AppHost.AppHost";
    private const string ServicesType = "Microsoft.Extensions.DependencyInjection.IServiceCollection";

    private const string ProviderResult = "System.Collections.Generic.IReadOnlyDictionary<string, System.Delegate>";

    private static readonly DiagnosticDescriptor notValid = Rule("APPHOST001", "The manifest is not valid", "{0}: {1}");
    private static readonly DiagnosticDescriptor noHost = Rule("APPHOST002", "A host is not referenced",
        "The host '{0}' in {1} is not in a referenced assembly. The referenced hosts are: {2}.");
    private static readonly DiagnosticDescriptor sameName = Rule("APPHOST005", "Two hosts have the same name",
        "Two host classes have the name '{0}': {1}. Rename one of them.");
    private static readonly DiagnosticDescriptor noConstructor = Rule("APPHOST006", "A host has no public constructor without required parameters",
        "The host {0} needs a public constructor with no required parameter. Each public, concrete AppHost subclass is a host; it reads its command line in Configure(string[] args).");
    private static readonly DiagnosticDescriptor noHosts = Rule("APPHOST004", "No host",
        "{0} selects no host. Reference a host project or package, for example ABox.AppHost.Console.");

    private static readonly DiagnosticDescriptor noSetup = Rule("APPHOST007", "The setup method is not found",
        "The setup '{0}' of {1} is not found. Give the full name of a static method with one parameter, IServiceCollection, for example Shop.Setup.AddShop.");

    private static readonly DiagnosticDescriptor noTarget = Rule("APPHOST008", "An operation is not found",
        "The operation '{0}' of {1} is not found. Give the full name of a type, or of one public method that has no overload, for example Shop.Orders.Place.");
    private static readonly DiagnosticDescriptor noProvider = Rule("APPHOST009", "The provider is not valid",
        "The provider '{0}' of {1} is not valid. Give the full name of a class that implements ABox.AppHost.IOperationProvider, or of a static method: IReadOnlyDictionary<string, Delegate> Name().");

    private static readonly DiagnosticDescriptor noHostedApp = Rule("APPHOST010", "The hosted app needs the SDK",
        "Nothing reads \"hostedApp\" of {0}. Use the MSBuild SDK ABox.AppHost.Sdk, or remove the key and reference the project of the app.");

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableArray<ManifestFile>> manifests = context.AdditionalTextsProvider
            .Where(file => string.Equals(Path.GetFileName(file.Path), ManifestName, StringComparison.OrdinalIgnoreCase))
            .Select((file, ct) => new ManifestFile(file.Path, file.GetText(ct)?.ToString() ?? ""))
            .Collect();
        IncrementalValueProvider<BuildValues> buildValues = context.AnalyzerConfigOptionsProvider.Select((options, _) => new BuildValues(
            Property(options.GlobalOptions, "AppHostTargetList"), Property(options.GlobalOptions, "AppHostProjects"), Property(options.GlobalOptions, "AppHostHostedApp")));
        context.RegisterSourceOutput(manifests.Combine(buildValues).Combine(context.CompilationProvider), (output, input) =>
        {
            ImmutableArray<ManifestFile> files = input.Left.Left;
            if(files.Length > 0)
                Write(output, files[0], input.Left.Right, input.Right);
        });
    }

    private static string Property(AnalyzerConfigOptions options, string name)
    {
        return options.TryGetValue("build_property." + name, out string? value) ? value : "";
    }

    private static void Write(SourceProductionContext output, ManifestFile manifestFile, BuildValues buildValues, Compilation compilation)
    {
        string path = manifestFile.Path;
        Manifest manifest;
        try
        {
            manifest = Manifest.Read(manifestFile.Text);
        }
        catch(FormatException e)
        {
            output.ReportDiagnostic(Diagnostic.Create(notValid, Location.None, path, e.Message));
            return;
        }
        if(manifest.HostedApp is not null && buildValues.HostedApp.Length == 0)
            output.ReportDiagnostic(Diagnostic.Create(noHostedApp, Location.None, path));
        List<string> listed = Names(buildValues.Targets);
        List<FoundHost> hosts = SelectHosts(output, path, listed.Count > 0 ? listed : manifest.Hosts, ReferencedHosts(output, compilation));
        List<string> compose = new List<string>();
        if(manifest.Setup is { } setup && SetupCall(output, compilation, setup, path) is { } call)
            compose.Add(call);
        switch(manifest.Discovery)
        {
            case Discovery.Messages { GroupRoot: { } root }:
                compose.Add($"app.UseGroupRoot({Literal(root)});");
                break;
            case Discovery.Methods methods:
                compose.Add("app.WithoutMessageIntegration();");
                foreach(MethodEntry methodEntry in methods.Entries)
                {
                    if(ExposeCall(output, compilation, methodEntry.Group, methodEntry.Target, path) is { } expose)
                        compose.Add(expose);
                }
                break;
            case Discovery.Provider provider:
                compose.Add("app.WithoutMessageIntegration();");
                if(ProviderCall(output, compilation, provider.Name, path) is { } use)
                    compose.Add(use);
                break;
        }
        List<string> scanned = Names(buildValues.Projects).Where(name => name != "ABox.AppHost" && !name.StartsWith("ABox.AppHost.", StringComparison.Ordinal)).ToList();
        if(scanned.Count > 0)
        {
            compose.Add("app.ScanTypes(typeof(AppHostRegistration).Assembly);");
            compose.AddRange(scanned.Select(name => $"app.ScanTypes(global::System.Reflection.Assembly.Load({Literal(name)}));"));
        }

        StringBuilder code = new StringBuilder()
            .AppendLine("// <auto-generated/> Written by ABox.AppHost.Generators from apphost.json.")
            .AppendLine("#pragma warning disable CA2255")
            .AppendLine("file static class AppHostRegistration {")
            .AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("    internal static void Register() {");
        foreach(FoundHost host in hosts)
        {
            code.AppendLine($"        global::ABox.AppHost.AppBuilder.Register(new global::ABox.AppHost.HostOption({Literal(host.Name)}, () => new {host.Type}()));");
        }
        if(compose.Count > 0)
        {
            code.AppendLine("        global::ABox.AppHost.AppBuilder.AddComposition(static app => {");
            foreach(string line in compose)
                code.AppendLine("            " + line);
            code.AppendLine("        });");
        }
        code.AppendLine("    }").AppendLine("}");
        output.AddSource("AppHostRegistration.g.cs", SourceText.From(code.ToString(), Encoding.UTF8));
    }

    private static List<FoundHost> ReferencedHosts(SourceProductionContext output, Compilation compilation)
    {
        List<FoundHost> result = new List<FoundHost>();
        INamedTypeSymbol? baseType = compilation.GetTypeByMetadataName(HostBase);
        if(baseType is null)
            return result;
        IAssemblySymbol core = baseType.ContainingAssembly;
        foreach(IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if(!assembly.Modules.Any(module => module.ReferencedAssemblySymbols.Any(reference => SymbolEqualityComparer.Default.Equals(reference, core))))
            {
                continue;
            }
            foreach(INamedTypeSymbol? type in Types(assembly.GlobalNamespace).Where(type => IsHost(type, baseType)))
            {
                string display = Display(type);
                if(!HasDefaultConstructor(type))
                {
                    output.ReportDiagnostic(Diagnostic.Create(noConstructor, Location.None, display));
                    continue;
                }
                string name = type.Name.EndsWith("Host", StringComparison.Ordinal) && type.Name.Length > 4 ? type.Name.Substring(0, type.Name.Length - 4) : type.Name;
                result.Add(new FoundHost(name, display));
            }
        }
        return result.OrderBy(host => host.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsHost(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        if(type.IsAbstract || type.IsGenericType || type.DeclaredAccessibility != Accessibility.Public || type.ContainingType is not null)
            return false;
        for(INamedTypeSymbol? current = type.BaseType; current is not null; current = current.BaseType)
        {
            if(SymbolEqualityComparer.Default.Equals(current, baseType))
                return true;
        }
        return false;
    }

    private static bool HasDefaultConstructor(INamedTypeSymbol type)
    {
        return type.InstanceConstructors.Any(constructor =>
            constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.All(parameter => parameter.IsOptional));
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space)
    {
        foreach(INamedTypeSymbol type in space.GetTypeMembers())
            yield return type;
        foreach(INamespaceSymbol inner in space.GetNamespaceMembers())
        {
            foreach(INamedTypeSymbol type in Types(inner))
                yield return type;
        }
    }

    private static List<FoundHost> SelectHosts(SourceProductionContext output, string path, IReadOnlyList<string>? listed, List<FoundHost> referenced)
    {
        foreach(IGrouping<string, FoundHost> group in referenced.GroupBy(host => host.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            output.ReportDiagnostic(Diagnostic.Create(sameName, Location.None, group.Key, string.Join(", ", group.Select(host => host.Type))));
        }
        string names = string.Join(", ", referenced.Select(host => host.Name));
        List<FoundHost> result = new List<FoundHost>();
        if(listed is null)
        {
            result.AddRange(referenced);
        }
        else
        {
            foreach(string name in listed)
            {
                FoundHost? found = referenced.FirstOrDefault(host => string.Equals(host.Name, name, StringComparison.OrdinalIgnoreCase));
                if(found is null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(noHost, Location.None, name, path, names.Length == 0 ? "none" : names));
                }
                else
                {
                    result.Add(found);
                }
            }
        }
        if(result.Count == 0 && referenced.Count == 0)
            output.ReportDiagnostic(Diagnostic.Create(noHosts, Location.None, path));
        return result;
    }

    private static string? SetupCall(SourceProductionContext output, Compilation compilation, string setup, string path)
    {
        IMethodSymbol? method = Methods(compilation, setup).FirstOrDefault(m => m is { IsStatic: true, IsGenericMethod: false, Parameters.Length: 1 }
            && m.Parameters[0].Type.ToDisplayString() == ServicesType);
        if(method is null)
        {
            output.ReportDiagnostic(Diagnostic.Create(noSetup, Location.None, setup, path));
            return null;
        }
        return $"{Display(method.ContainingType)}.{method.Name}(app.Services);";
    }

    private static string? ExposeCall(SourceProductionContext output, Compilation compilation, string? group, string target, string path)
    {
        string groupText = group is null ? "null" : Literal(group);
        if(compilation.GetTypeByMetadataName(target.Trim()) is { } type)
            return $"app.Expose(typeof({Display(type)}), {groupText});";
        List<IMethodSymbol> methods = Methods(compilation, target).Where(method => method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public }).ToList();
        if(methods.Count == 1)
            return $"app.Expose(typeof({Display(methods[0].ContainingType)}), {groupText}, {Literal(methods[0].Name)});";
        output.ReportDiagnostic(Diagnostic.Create(noTarget, Location.None, target, path));
        return null;
    }

    private static string? ProviderCall(SourceProductionContext output, Compilation compilation, string name, string path)
    {
        if(compilation.GetTypeByMetadataName(name.Trim()) is { TypeKind: TypeKind.Class, IsAbstract: false } type
            && type.AllInterfaces.Any(i => i.ToDisplayString() == "ABox.AppHost.IOperationProvider"))
        {
            return $"app.AddProvider<{Display(type)}>();";
        }
        if(Methods(compilation, name).FirstOrDefault(m => m is { IsStatic: true, IsGenericMethod: false, Parameters.Length: 0 }
            && m.ReturnType.ToDisplayString() == ProviderResult) is { } method)
        {
            return $"app.AddProvider({Display(method.ContainingType)}.{method.Name});";
        }
        output.ReportDiagnostic(Diagnostic.Create(noProvider, Location.None, name, path));
        return null;
    }

    private static List<string> Names(string list)
    {
        return [.. list.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(name => name.Trim()).Distinct()];
    }

    private static IEnumerable<IMethodSymbol> Methods(Compilation compilation, string fullName)
    {
        string name = fullName.Trim();
        int dot = name.LastIndexOf('.');
        return dot <= 0 || compilation.GetTypeByMetadataName(name.Substring(0, dot)) is not { } type ? []
            : type.GetMembers(name.Substring(dot + 1)).OfType<IMethodSymbol>().Where(m => compilation.IsSymbolAccessibleWithin(m, compilation.Assembly));
    }

    private static string Display(INamedTypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    private static string Literal(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private static DiagnosticDescriptor Rule(string id, string title, string message)
    {
        return new(id, title, message, "ABox.AppHost", DiagnosticSeverity.Error, isEnabledByDefault: true);
    }
}
