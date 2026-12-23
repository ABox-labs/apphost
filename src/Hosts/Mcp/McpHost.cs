using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace ABox.AppHost.Hosts;

public class McpHost: AppHost
{
    private readonly HostLoop loop = new();
    private readonly Stream? input;
    private readonly Stream? output;
    private McpServer? server;

    public McpHost(Stream? input = null, Stream? output = null)
    {
        this.input = input;
        this.output = output;
    }

    protected override void Configure(string[] args)
    {
    }

    protected virtual string ServerName => "apphost";

    protected override void Start(IApp app)
    {
        ILoggerFactory? logs = Services!.GetService<ILoggerFactory>();
        ITransport transport = input is not null && output is not null
            ? new StreamServerTransport(input, output, ServerName, logs)
            : new StdioServerTransport(ServerName, logs);
        server = McpServer.Create(transport, McpTools.Options(ServerName, Channel), logs, Services);
        if(input is null)
        {
            loop.ListenForSignals(() => app.RequestStop());
        }
        loop.Run(async ct =>
        {
            try
            {
                await server.RunAsync(ct).ConfigureAwait(false);
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested)
            {
                return;
            }
            app.RequestStop();
        });
    }

    protected override void Stop()
    {
        loop.Stop();
        server?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
