using ABox.Messages.Bus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ABox.AppHost;

internal static class BusSends
{
    public static async Task<IMessageResult> PublishAsync(IServiceProvider scope, object message, CancellationToken ct)
    {
        try
        {
            return await scope.GetRequiredService<MessageBus>().SendObject(message, ct).ConfigureAwait(false);
        }
        catch(Exception e) when(e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            scope.GetService<ILoggerFactory>()?.CreateLogger<AppHost>().LogError(e, "{Message} failed.", message.GetType().Name);
            return (Result<Unit>)Errors.Of(Errors.Failed, e.Message);
        }
    }
}
