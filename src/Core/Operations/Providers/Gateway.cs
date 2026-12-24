using ABox.Messages.Bus.Diagnostics;
using ABox.Messages.Catalog;
using ABox.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class Gateway: IOperationProvider
{
    private readonly IServiceProvider app;
    private readonly SetupDiagnostics diagnostics;
    private readonly MessageProvider commands;

    public Gateway(IServiceProvider app)
    {
        this.app = app ?? throw new ArgumentNullException(nameof(app));
        commands = new MessageProvider(Need<ISerializer>(app), Need<MessageCatalog>(app), gateway: this);
        diagnostics = Need<SetupDiagnostics>(app);
    }

    public void Describe(OperationSet set)
    {
        commands.Describe(set);
    }

    public void CheckStart()
    {
        diagnostics.Check();
    }

    public async Task<IMessageResult> SendAsync(object message, CancellationToken ct)
    {
        await using AsyncServiceScope scope = app.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        return await BusSends.PublishAsync(scope.ServiceProvider, message, ct).ConfigureAwait(false);
    }

    private static T Need<T>(IServiceProvider app) where T : notnull
    {
        return app.GetService<T>() ?? throw new InvalidOperationException(
            $"The gateway needs {typeof(T).Name} in the container of the app. "
            + "Register the type scan (AddTypeScan), the serializer (AddSerializer) and the bus (AddBus) there.");
    }
}
