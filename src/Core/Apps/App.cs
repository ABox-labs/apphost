using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace ABox.AppHost;

public abstract partial class App: IApp, IAsyncDisposable
{
    private readonly object gate = new();
    private readonly ManualResetEventSlim stopped = new();
    private readonly TaskCompletionSource<int> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AppHost? host;
    private IServiceProvider? services;
    private SynchronizationContext? appThread;
    private AppState state;
    private bool ran;
    private bool requested;
    private bool queued;
    private int startThread = -1;
    private int exitCode;
    private Exception? stopError;

    public AppState State
    {
        get
        {
            lock(gate)
            {
                return state;
            }
        }
    }

    public Task<int> Completion
    {
        get
        {
            lock(gate)
            {
                return ran ? completion.Task : throw new InvalidOperationException(
                    $"{GetType().Name} does not run. Run it with AppBuilder<{GetType().Name}>.WithHost(host).Run().");
            }
        }
    }

    protected IServiceProvider? Services
    {
        get
        {
            lock(gate)
            {
                return services;
            }
        }
    }

    public TaskAwaiter<int> GetAwaiter()
    {
        return Completion.GetAwaiter();
    }

    public Task<IMessageResult> SendAsync(object message, CancellationToken ct = default)
    {
        AppHost? target;
        lock(gate)
        {
            target = state == AppState.Running ? host : null;
        }
        return target is null
            ? Task.FromResult<IMessageResult>((Result<Unit>)Errors.Of(Errors.NotRunning, $"{GetType().Name} does not run."))
            : target.RouteAsync(message, ct, null);
    }

    public async Task<Result<TResult>> SendAsync<TResult>(IMessage<TResult> message, CancellationToken ct = default)
    {
        IMessageResult result = await SendAsync((object)message, ct).ConfigureAwait(false);
        return result is Result<TResult> typed ? typed
            : result.Error is { } error ? error
            : throw new InvalidOperationException($"{message.GetType().Name} gave a {result.Value?.GetType().Name}, not a {typeof(TResult).Name}.");
    }

    public void Stop(int exitCode = 0)
    {
        lock(gate)
        {
            if(!ran || state == AppState.Stopped)
            {
                return;
            }
            if(!requested)
            {
                requested = true;
                this.exitCode = exitCode;
            }
        }
        if(OnAppThread() && !InStart() && !SendFlow.IsInside)
        {
            StopNow(rethrow: true);
            return;
        }
        RequestStop(exitCode);
        if(SendFlow.IsInside || InStart())
        {
            return;
        }
        stopped.Wait();
        Exception? error;
        lock(gate)
        {
            error = stopError;
        }
        if(error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock(gate)
        {
            if(!ran)
            {
                return;
            }
        }
        RequestStop();
        try
        {
            await completion.Task.ConfigureAwait(false);
        }
        catch
        {
        }
        GC.SuppressFinalize(this);
    }

    protected internal virtual void Compose(AppComposition app)
    {
    }

    protected virtual void OnStart()
    {
    }

    protected virtual void OnStop()
    {
    }
}
