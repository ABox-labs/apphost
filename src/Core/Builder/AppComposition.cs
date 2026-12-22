namespace ABox.AppHost;

using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;

// What an app adds in its one composition hook (App.Compose): its services and its operations.
// The operations come from providers: exposed methods (Expose), single operations (AddOperation), providers of the app
// or the library (AddProvider), and each handled ICommand type of the type scan.
public sealed class AppComposition {
    internal AppComposition(IServiceCollection services) {
        Services = services;
    }

    public IServiceCollection Services { get; }

    // Exposes the methods of TTarget (the Expose rule of OperationSet). TTarget is a singleton, unless the app
    // registers it.
    public AppComposition Expose<TTarget>(string? group = null, params string[] methods) where TTarget : class =>
        Expose(typeof(TTarget), group, methods);

    public AppComposition Expose(Type target, string? group = null, params string[] methods) {
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsAbstract) {
            Services.TryAddSingleton(target);
        }
        return AddProvider(set => set.Expose(target, group, methods));
    }

    // Adds a provider: a class that lists operations in code.
    public AppComposition AddProvider<TProvider>() where TProvider : class, IOperationProvider {
        Services.AddSingleton<IOperationProvider, TProvider>();
        return this;
    }

    // Adds the provider method of a library: names, each with a delegate.
    public AppComposition AddProvider(Func<IReadOnlyDictionary<string, Delegate>> list) {
        ArgumentNullException.ThrowIfNull(list);
        Services.AddSingleton<IOperationProvider>(new LibraryProvider(list));
        return this;
    }

    // The namespace above the groups of the commands. A command with no static Group gets the first part of its
    // namespace below the root. Without a root, such a command has no group.
    public AppComposition UseGroupRoot(string root) {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Services.AddSingleton(new GroupRoot(root.Trim()));
        return this;
    }

    // Adds one operation that calls a delegate.
    public AppComposition AddOperation(string name, Delegate run) => AddOperation(name, null, run);

    public AppComposition AddOperation(string name, string? description, Delegate run, Effect effect = Effect.Write) {
        ArgumentNullException.ThrowIfNull(run);
        return AddProvider(set => set.Add(name, description, run, effect));
    }

    // Adds assemblies to the type scan: the default provider finds the commands, the handlers and the stages there.
    // Each call adds. Without a call, the scan is the assembly of the app class and the entry assembly.
    public AppComposition ScanTypes(params Assembly[] assemblies) {
        ArgumentNullException.ThrowIfNull(assemblies);
        if (Services.LastOrDefault(d => d.ImplementationInstance is ScanList)?.ImplementationInstance is not ScanList list) {
            list = new ScanList();
            Services.AddSingleton(list);
        }
        list.Assemblies.AddRange(assemblies);
        return this;
    }

    // Fronts an app that keeps its own container: its handled commands become operations, and each send goes to its
    // own bus. The container needs the type scan, the serializer and the bus of the shared libraries. With a gateway,
    // the commands of the gateway belong to it, so each command has one owner. The type scan of AppHost stays,
    // so the stages of the app still run on its other operations. The app owns the container and disposes it.
    public AppComposition AddGateway(IServiceProvider app) {
        ArgumentNullException.ThrowIfNull(app);
        var gateway = new Gateway(app);
        Services.AddSingleton(gateway);
        Services.AddSingleton<IOperationProvider>(gateway);
        return this;
    }

    // Removes the default provider: no command of the type scan is an operation.
    public AppComposition WithoutMessageIntegration() {
        Services.AddSingleton<NoMessages>();
        return this;
    }

    AppComposition AddProvider(Action<OperationSet> describe) {
        Services.AddSingleton<IOperationProvider>(new InlineProvider(describe));
        return this;
    }
}

// The app removed the default provider. The builder reads this after the app steps.
sealed class NoMessages;
