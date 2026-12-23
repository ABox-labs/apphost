using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public abstract partial class AppHost
{
    internal void Claim()
    {
        if(Interlocked.Exchange(ref claimed, 1) == 1)
        {
            throw new InvalidOperationException($"{GetType().Name} is for one app only. Give a new host to each AppBuilder.");
        }
    }

    internal HostArguments ReadArguments()
    {
        return Arguments(Args);
    }

    internal IServiceCollection NewServices()
    {
        return CreateServices();
    }

    internal void UseArgs(string[] args)
    {
        Args = args ?? throw new ArgumentNullException(nameof(args));
        Configure(Args);
    }

    internal void AddServices(IServiceCollection services)
    {
        ConfigureServices(services);
    }

    internal IServiceProvider NewProvider(IServiceCollection services, Func<IServiceCollection, IServiceProvider>? container)
    {
        return BuildProvider(services, container);
    }

    internal void Begin(IServiceProvider provider, IApp app)
    {
        OperationCatalog found = provider.GetRequiredService<OperationCatalog>();
        provider.GetService<Pipelines>()?.CheckStart();
        foreach(Gateway gateway in provider.GetServices<Gateway>())
        {
            gateway.CheckStart();
        }
        lock(gate)
        {
            services = provider;
            catalog = found;
            running = true;
        }
        Start(app);
    }

    internal async Task<IMessageResult> RouteAsync(object message, CancellationToken ct, IServiceProvider? scope)
    {
        ArgumentNullException.ThrowIfNull(message);
        IServiceProvider root;
        OperationCatalog operations;
        lock(gate)
        {
            if(!running || services is null || catalog is null)
            {
                return (Result<Unit>)Errors.Of(Errors.NotRunning, $"{GetType().Name} does not run.");
            }
            root = services;
            operations = catalog;
            sends++;
            noSends.Reset();
        }
        try
        {
            SendFlow.Enter();
            Gateway? gateway;
            if(message is Operation operation)
            {
                Result<OperationEntry> found = operations.Find(operation.Name);
                if(found.Error is { } unknown)
                {
                    return (Result<Unit>)unknown;
                }
                Result<object> made = found.Value.ToMessage(operation.Values);
                if(made.Error is { } invalid)
                {
                    return (Result<Unit>)invalid;
                }
                message = made.Value;
                gateway = found.Value.Gateway;
            }
            else if(operations.Of(message.GetType()) is { } entry)
            {
                gateway = entry.Gateway;
            }
            else
            {
                return (Result<Unit>)Errors.Of(Errors.NotExposed,
                    $"The app does not expose {message.GetType().Name}. A send needs the command of an operation.");
            }
            if(gateway is not null)
            {
                return await gateway.SendAsync(message, ct).ConfigureAwait(false);
            }
            if(scope is not null)
            {
                return await BusSends.PublishAsync(scope, message, ct).ConfigureAwait(false);
            }
            await using AsyncServiceScope owned = root.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            return await BusSends.PublishAsync(owned.ServiceProvider, message, ct).ConfigureAwait(false);
        }
        finally
        {
            lock(gate)
            {
                if(--sends == 0)
                {
                    noSends.Set();
                }
            }
        }
    }
}
