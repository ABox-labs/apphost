namespace ABox.AppHost.Hosts;

public class PipeHost: AppHost
{
    private readonly HostLoop loop = new();
    private readonly TextReader input;
    private readonly TextWriter output;

    public PipeHost(TextReader? input = null, TextWriter? output = null)
    {
        this.input = input ?? System.Console.In;
        this.output = output ?? System.Console.Out;
    }

    protected override void Configure(string[] args)
    {
    }

    protected override void Start(IApp app)
    {
        loop.ListenForSignals(() => app.RequestStop()).Run(ct => ReadAsync(app, ct));
    }

    protected override void Stop()
    {
        loop.Stop();
    }

    private async Task ReadAsync(IApp app, CancellationToken ct)
    {
        while(await input.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            if(string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            string answer = await PipeProtocol.AnswerAsync(line, Channel, ct).ConfigureAwait(false);
            await output.WriteLineAsync(answer).ConfigureAwait(false);
            await output.FlushAsync(ct).ConfigureAwait(false);
        }
        app.RequestStop();
    }
}
