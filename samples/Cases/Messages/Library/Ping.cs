using ABox.Messages.Envelopes;
using ABox.Messages.Envelopes.Results;
using ABox.Messages.Handlers;
using ABox.Messages.Messages;

namespace PingPong.Features.Rally.Slices.Ping;

public sealed record Ping(string Player): Command<Pong>
{
    public override string Key => "rally/ping";
}

public sealed record Pong(string Text);

public sealed class PingHandler: Handler<Ping, Pong>
{
    public override Task<Result<Pong>> HandleAsync(IEnvelope<Ping> envelope)
    {
        return Task.FromResult<Result<Pong>>(new Pong($"pong {envelope.Message.Player}"));
    }
}
