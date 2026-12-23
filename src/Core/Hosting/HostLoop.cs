namespace ABox.AppHost;

public sealed class HostLoop
{
    private readonly CancellationTokenSource cancel = new();
    private StopSignals? signals;
    private Task? work;

    public CancellationToken Token => cancel.Token;

    public HostLoop ListenForSignals(Action onSignal)
    {
        signals = StopSignals.Listen(onSignal);
        return this;
    }

    public void Run(Func<CancellationToken, Task> run)
    {
        work = Task.Run(() => run(cancel.Token));
    }

    public void Cancel()
    {
        cancel.Cancel();
    }

    public void Stop()
    {
        signals?.Dispose();
        cancel.Cancel();
        try
        {
            work?.GetAwaiter().GetResult();
        }
        catch(OperationCanceledException)
        {
        }
    }
}
