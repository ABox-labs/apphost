using ABox.AppHost;
using ABox.Messages.Behaviours.Hooks;
using ABox.Messages.Envelopes;
using ABox.Messages.Envelopes.Results;
using ABox.Messages.Messages;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public sealed class CallLog(ILogger<CallLog> log): AfterHook<IMessage>
{
    public override Task AfterAsync(IEnvelope<IMessage> envelope, IMessageResult outcome)
    {
        string name = envelope.Message is OperationCall call ? call.Name : envelope.Message.GetType().Name;
        if(outcome.Error is { } error)
        {
            log.LogWarning("{Operation} failed: {Code}", name, error.Code);
        }
        else
        {
            log.LogInformation("{Operation} ran.", name);
        }
        return Task.CompletedTask;
    }
}
