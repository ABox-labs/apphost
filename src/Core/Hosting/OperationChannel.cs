using ABox.Messages.Bus.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class OperationChannel(
    OperationCatalog catalog, IServiceScopeFactory scopes, SetupDiagnostics diagnostics, IEnumerable<Gateway> gateways): IOperationChannel
{
    private readonly AsyncLocal<bool> insideSend = new();
    private readonly CountdownEvent pending = new(1);
    private readonly SendDeadline deadline = new();
    private bool closed;

    public bool IsInsideSend => insideSend.Value;

    public IReadOnlyList<OperationInfo> Operations => catalog.Operations;

    public Result<OperationInfo> Find(string name)
    {
        Result<OperationEntry> found = catalog.Find(name);
        return found.Error is { } error ? error : found.Value.Info;
    }

    public void CheckStart()
    {
        diagnostics.Check();
        foreach(Gateway gateway in gateways)
        {
            gateway.CheckStart();
        }
    }

    public void Close(TimeSpan limit)
    {
        if(!Interlocked.Exchange(ref closed, true))
        {
            deadline.Start(limit);
            pending.Signal();
        }
    }

    public void WaitForSends()
    {
        deadline.WaitFor(pending);
    }

    public Task<IMessageResult> SendAsync(object message, CancellationToken ct = default, IServiceProvider? scope = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        if(Volatile.Read(ref closed) || !pending.TryAddCount())
        {
            return Task.FromResult<IMessageResult>((Result<Unit>)Errors.Of(Errors.NotRunning, "The app does not run."));
        }
        Task<IMessageResult> send = RunAsync(message, scope, ct);
        _ = send.ContinueWith(_ => pending.Signal(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return send;
    }

    private async Task<IMessageResult> RunAsync(object message, IServiceProvider? scope, CancellationToken ct)
    {
        insideSend.Value = true;
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Cancelled);
        try
        {
            return await deadline.WaitAsync(RouteAsync(message, scope, either.Token)).ConfigureAwait(false);
        }
        catch(OperationCanceledException) when(deadline.Cancelled.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return (Result<Unit>)Errors.Of(Errors.NotRunning, "The app stopped before the send ended.");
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
