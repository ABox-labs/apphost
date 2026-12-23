using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class OperationChannel(
    OperationCatalog catalog, IServiceScopeFactory scopes, Pipelines pipelines, IEnumerable<Gateway> gateways): IOperationChannel
{
    private readonly object gate = new();
    private readonly ManualResetEventSlim noSends = new(initialState: true);
    private bool closed;
    private int sends;

    public IReadOnlyList<OperationInfo> Operations => catalog.Operations;

    public Result<OperationInfo> Find(string name)
    {
        Result<OperationEntry> found = catalog.Find(name);
        return found.Error is { } error ? error : found.Value.Info;
    }

    public void CheckStart()
    {
        pipelines.CheckStart();
        foreach(Gateway gateway in gateways)
        {
            gateway.CheckStart();
        }
    }

    public void Close()
    {
        lock(gate)
        {
            closed = true;
        }
    }

    public void WaitForSends()
    {
        if(!SendFlow.IsInside)
        {
            noSends.Wait();
        }
    }

    public async Task<IMessageResult> SendAsync(object message, CancellationToken ct = default, IServiceProvider? scope = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock(gate)
        {
            if(closed)
            {
                return (Result<Unit>)Errors.Of(Errors.NotRunning, "The app does not run.");
            }
            sends++;
            noSends.Reset();
        }
        try
        {
            SendFlow.Enter();
            return await RouteAsync(message, scope, ct).ConfigureAwait(false);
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

    private async Task<IMessageResult> RouteAsync(object message, IServiceProvider? scope, CancellationToken ct)
    {
        Gateway? gateway;
        if(message is Operation operation)
        {
            Result<OperationEntry> found = catalog.Find(operation.Name);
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
        else if(catalog.Of(message.GetType()) is { } entry)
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
        await using AsyncServiceScope owned = scopes.CreateAsyncScope();
        return await BusSends.PublishAsync(owned.ServiceProvider, message, ct).ConfigureAwait(false);
    }
}
