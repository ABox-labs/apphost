using ABox.Messages.Envelopes;
using ABox.Messages.Envelopes.Results;
using ABox.Messages.Handlers;
using ABox.Messages.Messages;

namespace Lib.Features.Doors;

public sealed record Leave(string Name): Command<Left>;

public sealed record Left(string Text);

public sealed class LeaveHandler: Handler<Leave, Left> {
    public override Task<Result<Left>> HandleAsync(IEnvelope<Leave> envelope) =>
        Task.FromResult<Result<Left>>(new Left($"Bye {envelope.Message.Name}"));
}
