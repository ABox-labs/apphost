namespace ABox.AppHost;

using ABox.Serialization;
using ABox.TypeScan;
using Microsoft.Extensions.DependencyInjection;

// The gateway to an app that keeps its own container (for example an encapsulated VSA app). The app gives only its
// service provider: the gateway reads the serializer, the type scan and the bus from it. Each handled ICommand of
// that container is an operation, and each send goes to the bus of that container. So the app has no AppHost code.
// The app owns its container: the gateway does not dispose it.
sealed class Gateway : IOperationProvider {
    readonly IServiceProvider app;
    readonly Pipelines pipelines;
    readonly MessageProvider commands;

    public Gateway(IServiceProvider app) {
        this.app = app ?? throw new ArgumentNullException(nameof(app));
        var serializer = Need<ISerializer>(app);
        var types = Need<TypesOf>(app);
        pipelines = Need<Pipelines>(app);
        commands = new MessageProvider(serializer, types, pipelines, gateway: this);
    }

    public void Describe(OperationSet set) => commands.Describe(set);

    // The checks of the bus of the app container: a command with a bad shape fails at the start, not at its first send.
    public void CheckStart() => pipelines.CheckStart();

    // The scope is a scope of the app container, not of the AppHost container.
    public async Task<IMessageResult> SendAsync(object message, CancellationToken ct) {
        await using var scope = app.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        return await BusSends.PublishAsync(scope.ServiceProvider, message, ct).ConfigureAwait(false);
    }

    static T Need<T>(IServiceProvider app) where T : notnull =>
        app.GetService<T>() ?? throw new InvalidOperationException(
            $"The gateway needs {typeof(T).Name} in the container of the app. "
            + "Register the type scan (AddTypeScan), the serializer (AddSerializer) and the bus (AddBus) there.");
}
