namespace ABox.AppHost;

internal sealed class AppLifecycle(string name, Func<Exception?> close)
{
    private readonly Lock gate = new();
    private readonly TaskCompletionSource<int> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AppPhase phase = AppPhase.Created;
    private AppThread thread = new(null);
    private int worker;
    private int? exitCode;

    public AppState State => Phase switch
    {
        AppPhase.Starting => AppState.Starting,
        AppPhase.Running or AppPhase.StopRequested => AppState.Running,
        AppPhase.Stopping => AppState.Stopping,
        _ => AppState.Stopped,
    };

    public bool HasStarted => Phase >= AppPhase.Starting;

    public bool TakesSends => Phase is AppPhase.Starting or AppPhase.Running or AppPhase.StopRequested;

    public Task<int> Completion => HasStarted ? completion.Task : throw new InvalidOperationException(
        $"{name} does not run. Run it with AppBuilder<{name}>.WithHost(host).Run().");

    private AppPhase Phase
    {
        get
        {
            lock(gate)
            {
                return phase;
            }
        }
    }

    public void Claim()
    {
        lock(gate)
        {
            if(phase != AppPhase.Created)
            {
                throw new InvalidOperationException($"{name} already ran. Give a new app to each AppBuilder.");
            }
            phase = AppPhase.Composing;
        }
    }

    public void BeginStart()
    {
        lock(gate)
        {
            phase = AppPhase.Starting;
            thread = new AppThread(SynchronizationContext.Current);
            worker = Environment.CurrentManagedThreadId;
        }
    }

    public void EndStart()
    {
        bool stops;
        lock(gate)
        {
            stops = exitCode is not null;
            phase = stops ? AppPhase.StopRequested : AppPhase.Running;
        }
        if(stops)
        {
            thread.Post(Close);
        }
    }

    public void FailStart(Exception error)
    {
        End(error);
    }

    public void RequestStop(int code)
    {
        if(AcceptStop(code))
        {
            thread.Post(Close);
        }
    }

    public void Stop(int code, bool insideSend)
    {
        if(Phase is AppPhase.Created or AppPhase.Composing or AppPhase.Stopped)
        {
            return;
        }
        if(insideSend || IsWorker())
        {
            RequestStop(code);
            return;
        }
        if(thread.IsCurrent)
        {
            AcceptStop(code);
            Close();
        }
        else
        {
            RequestStop(code);
        }
        completion.Task.GetAwaiter().GetResult();
    }

    private bool AcceptStop(int code)
    {
        lock(gate)
        {
            if(phase is not (AppPhase.Starting or AppPhase.Running))
            {
                return false;
            }
            exitCode ??= code;
            if(phase == AppPhase.Starting)
            {
                return false;
            }
            phase = AppPhase.StopRequested;
            return true;
        }
    }

    private void Close()
    {
        lock(gate)
        {
            if(phase != AppPhase.StopRequested)
            {
                return;
            }
            phase = AppPhase.Stopping;
            worker = Environment.CurrentManagedThreadId;
        }
        End(close());
    }

    private void End(Exception? error)
    {
        lock(gate)
        {
            phase = AppPhase.Stopped;
        }
        if(error is null)
        {
            completion.SetResult(exitCode ?? 0);
            return;
        }
        completion.SetException(error);
        _ = completion.Task.Exception;
    }

    private bool IsWorker()
    {
        lock(gate)
        {
            return phase is AppPhase.Starting or AppPhase.Stopping && worker == Environment.CurrentManagedThreadId;
        }
    }
}
