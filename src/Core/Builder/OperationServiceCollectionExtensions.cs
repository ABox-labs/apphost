using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

public static class OperationServiceCollectionExtensions
{
    public static IServiceCollection Expose<TTarget>(this IServiceCollection services, string? group = null, params string[] methods) where TTarget : class
    {
        return services.Expose(typeof(TTarget), group, methods);
    }

    public static IServiceCollection Expose(this IServiceCollection services, Type target, string? group = null, params string[] methods)
    {
        ArgumentNullException.ThrowIfNull(target);
        if(!target.IsAbstract)
        {
            services.TryAddSingleton(target);
        }
        return services.AddProvider(set => set.Expose(target, group, methods));
    }

    public static IServiceCollection AddOperation(this IServiceCollection services, string name, Delegate run)
    {
        return services.AddOperation(name, null, run);
    }

    public static IServiceCollection AddOperation(this IServiceCollection services, string name, string? description, Delegate run, Effect effect = Effect.Write)
    {
        ArgumentNullException.ThrowIfNull(run);
        return services.AddProvider(set => set.Add(name, description, run, effect));
    }

    public static IServiceCollection AddProvider<TProvider>(this IServiceCollection services) where TProvider : class, IOperationProvider
    {
        return services.AddSingleton<IOperationProvider, TProvider>();
    }

    public static IServiceCollection AddProvider(this IServiceCollection services, Func<IReadOnlyDictionary<string, Delegate>> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return services.AddSingleton<IOperationProvider>(new LibraryProvider(list));
    }

    public static IServiceCollection AddGateway(this IServiceCollection services, IServiceProvider app)
    {
        return services.AddSingleton<IOperationProvider>(new Gateway(app));
    }

    public static IServiceCollection WithoutMessageIntegration(this IServiceCollection services)
    {
        return services.AddSingleton(new NoMessages());
    }

    private static IServiceCollection AddProvider(this IServiceCollection services, Action<OperationSet> describe)
    {
        return services.AddSingleton<IOperationProvider>(new InlineProvider(describe));
    }
}

internal sealed class NoMessages;
