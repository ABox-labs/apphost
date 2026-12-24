using ABox.Messages.Envelopes;
using ABox.Messages.Handlers;

namespace ABox.AppHost;

internal sealed class OperationCallHandler: Handler<OperationCall, object?>
{
    public override async Task<Result<object?>> HandleAsync(IEnvelope<OperationCall> envelope)
    {
        return await envelope.Message.Operation.InvokeAsync(envelope.Message.Arguments, envelope.Services, envelope.Cancellation).ConfigureAwait(false);
    }
}
