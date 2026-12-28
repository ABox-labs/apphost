namespace ABox.AppHost.Hosts;

public class ConsoleHost: Host
{
    private readonly HostLoop loop = new();
    private readonly ConsoleOutput output;

    public ConsoleHost(TextWriter? output = null, TextWriter? error = null)
    {
        this.output = new ConsoleOutput(output ?? System.Console.Out, error ?? System.Console.Error);
    }

    protected override void Configure(string[] args)
    {
    }

    protected override void Start(IApp app)
    {
        ConsoleCommand command = ConsoleCommand.Parse(Args, Channel);
        if(command.IsHelp)
        {
            output.Help(Channel.Operations);
            app.RequestStop();
        }
        else if(command.Error is { } error)
        {
            output.Error(error);
            app.RequestStop(Errors.ExitCode(error));
        }
        else
        {
            loop.ListenForSignals(loop.Cancel).Run(ct => RunAsync(command.Operation!, app, ct));
        }
    }

    protected override void Stop()
    {
        loop.Stop();
    }

    protected virtual int ExitCodeOf(IMessageResult result)
    {
        return result switch
        {
            { Error: { } error } => Errors.ExitCode(error),
            { Value: IExitCode value } => value.ExitCode,
            _ => ExitCodeProperty(result.Value) ?? 0,
        };
    }

    private static int? ExitCodeProperty(object? value)
    {
        return (int?)value?.GetType().GetProperty(nameof(IExitCode.ExitCode), typeof(int))?.GetGetMethod()?.Invoke(value, null);
    }

    private async Task RunAsync(Operation operation, IApp app, CancellationToken ct)
    {
        try
        {
            IMessageResult result = await Channel.SendAsync(operation, ct).ConfigureAwait(false);
            await output.ResultAsync(result).ConfigureAwait(false);
            app.RequestStop(ExitCodeOf(result));
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested)
        {
            app.RequestStop(130);
        }
    }
}
