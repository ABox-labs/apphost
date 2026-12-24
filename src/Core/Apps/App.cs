using System.Runtime.CompilerServices;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public abstract class App: IApp, IAsyncDisposable
{
    private readonly AppLifecycle lifecycle;
    private Host? host;
    private IServiceProvider? services;
    private OperationChannel? channel;

    protected App()
    {
        lifecycle = new AppLifecycle(GetType().Name, Close);
    }

    public AppState State => lifecycle.State;

    public Task<int> Completion => lifecycle.Completion;

    protected IServiceProvider? Services => State == AppState.Stopped ? null : services;

    protected virtual TimeSpan StopLimit => TimeSpan.FromSeconds(30);

    public TaskAwaiter<int> GetAwaiter()
    {
        return Completion.GetAwaiter();
    }

    public Task<IMessageResult> SendAsync(object message, CancellationToken ct = default)
    {
        return lifecycle.TakesSends && channel is { } open
            ? open.SendAsync(message, ct)
            : Task.FromResult<IMessageResult>((Result<Unit>)Errors.Of(Errors.NotRunning, $"{GetType().Name} does not run."));
    }

    public async Task<Result<TResult>> SendAsync<TResult>(IMessage<TResult> message, CancellationToken ct = default)
    {
        IMessageResult result = await SendAsync((object)message, ct).ConfigureAwait(false);
        return result is Result<TResult> typed ? typed
            : result.Error is { } error ? error
            : throw new InvalidOperationException($"{message.GetType().Name} gave a {result.Value?.GetType().Name}, not a {typeof(TResult).Name}.");
    }

    public void RequestStop(int exitCode = 0)
    {
        lifecycle.RequestStop(exitCode);
    }

    public void Stop(int exitCode = 0)
    {
        lifecycle.Stop(exitCode, insideSend: channel is { IsInsideSend: true });
    }

    public async ValueTask DisposeAsync()
    {
        if(lifecycle.HasStarted)
        {
            RequestStop();
            await ((Task)Completion).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
        GC.SuppressFinalize(this);
    }

    protected internal virtual void Compose(InstallContext context)
    {
    }

    protected virtual void OnStart()
    {
    }

    protected virtual void OnStop()
    {
    }

    internal void Claim()
    {
        lifecycle.Claim();
    }

    internal void Start(Host runHost, IServiceProvider provider)
    {
        host = runHost;
        services = provider;
        lifecycle.BeginStart();
        try
        {
            channel = provider.GetRequiredService<OperationChannel>();
            channel.CheckStart();
            host.Attach(channel, provider);
            OnStart();
            host.Open(this);
        }
        catch(Exception e)
        {
            Steps.RunAll(CloseChannel, WaitForSends, DisposeContainer);
            lifecycle.FailStart(e);
            throw;
        }
        lifecycle.EndStart();
    }

    private Exception? Close()
    {
        return Steps.RunAll(OnStop, CloseChannel, host!.Close, WaitForSends, DisposeContainer);
    }

    private void CloseChannel()
    {
        channel?.Close(StopLimit);
    }

    private void WaitForSends()
    {
        channel?.WaitForSends();
    }

    private void DisposeContainer()
    {
        switch(services)
        {
            case IAsyncDisposable async:
                async.DisposeAsync().AsTask().GetAwaiter().GetResult();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }
}
