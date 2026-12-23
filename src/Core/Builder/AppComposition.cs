using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

public sealed class AppComposition
{
    internal AppComposition(IServiceCollection services)
    {
        Services = services;
    }

    public IServiceCollection Services { get; }

    public AppComposition Expose<TTarget>(string? group = null, params string[] methods) where TTarget : class
    {
        return Expose(typeof(TTarget), group, methods);
    }

    public AppComposition Expose(Type target, string? group = null, params string[] methods)
    {
        ArgumentNullException.ThrowIfNull(target);
        if(!target.IsAbstract)
        {
            Services.TryAddSingleton(target);
        }
        return AddProvider(set => set.Expose(target, group, methods));
    }

    public AppComposition AddProvider<TProvider>() where TProvider : class, IOperationProvider
    {
        Services.AddSingleton<IOperationProvider, TProvider>();
        return this;
    }

    public AppComposition AddProvider(Func<IReadOnlyDictionary<string, Delegate>> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        Services.AddSingleton<IOperationProvider>(new LibraryProvider(list));
        return this;
    }

    public AppComposition UseGroupRoot(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Services.AddSingleton(new GroupRoot(root.Trim()));
        return this;
    }

    public AppComposition AddOperation(string name, Delegate run)
    {
        return AddOperation(name, null, run);
    }

    public AppComposition AddOperation(string name, string? description, Delegate run, Effect effect = Effect.Write)
    {
        ArgumentNullException.ThrowIfNull(run);
        return AddProvider(set => set.Add(name, description, run, effect));
    }

    public AppComposition ScanTypes(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        if(Services.LastOrDefault(d => d.ImplementationInstance is ScanList)?.ImplementationInstance is not ScanList list)
        {
            list = new ScanList();
            Services.AddSingleton(list);
        }
        list.Assemblies.AddRange(assemblies);
        return this;
    }

    public AppComposition AddGateway(IServiceProvider app)
    {
        ArgumentNullException.ThrowIfNull(app);
        Gateway gateway = new Gateway(app);
        Services.AddSingleton(gateway);
        Services.AddSingleton<IOperationProvider>(gateway);
        return this;
    }

    public AppComposition WithoutMessageIntegration()
    {
        Services.AddSingleton<NoMessages>();
        return this;
    }

    private AppComposition AddProvider(Action<OperationSet> describe)
    {
        Services.AddSingleton<IOperationProvider>(new InlineProvider(describe));
        return this;
    }
}

internal sealed class NoMessages;
