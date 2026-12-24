using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

public static class InstallContextExtensions
{
    public static void Expose<TTarget>(this InstallContext context, string? group = null, params string[] methods) where TTarget : class
    {
        context.Expose(typeof(TTarget), group, methods);
    }

    public static void Expose(this InstallContext context, Type target, string? group = null, params string[] methods)
    {
        ArgumentNullException.ThrowIfNull(target);
        if(!target.IsAbstract)
        {
            context.Services.TryAddSingleton(target);
        }
        context.AddProvider(set => set.Expose(target, group, methods));
    }

    public static void AddOperation(this InstallContext context, string name, Delegate run)
    {
        context.AddOperation(name, null, run);
    }

    public static void AddOperation(this InstallContext context, string name, string? description, Delegate run, Effect effect = Effect.Write)
    {
        ArgumentNullException.ThrowIfNull(run);
        context.AddProvider(set => set.Add(name, description, run, effect));
    }

    public static void AddProvider<TProvider>(this InstallContext context) where TProvider : class, IOperationProvider
    {
        context.Services.AddSingleton<IOperationProvider, TProvider>();
    }

    public static void AddProvider(this InstallContext context, Func<IReadOnlyDictionary<string, Delegate>> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        context.Single<IOperationProvider>(new LibraryProvider(list));
    }

    public static void AddGateway(this InstallContext context, IServiceProvider app)
    {
        Gateway gateway = new Gateway(app);
        context.Single(gateway);
        context.Single<IOperationProvider>(gateway);
    }

    public static void UseGroupRoot(this InstallContext context, string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        context.Single(new GroupRoot(root.Trim()));
    }

    public static void WithoutMessageIntegration(this InstallContext context)
    {
        context.Single(new NoMessages());
    }

    private static void AddProvider(this InstallContext context, Action<OperationSet> describe)
    {
        context.Single<IOperationProvider>(new InlineProvider(describe));
    }
}

internal sealed class NoMessages;
