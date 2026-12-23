using ABox.Messages.Contracts;

namespace PingPong.Features.Rally.Slices.Ping;

public sealed record Ping(string Player): ICommand<Pong>;

public sealed record Pong(string Text): IResponse;

public sealed class PingHandler: IHandler<Ping, Pong>
{
    public TriggerScope? Scope => null;

    public int Priority => 0;

    public Task<Result<Pong>> HandleAsync(IEnvelope<Ping> envelope)
    {
        return Task.FromResult<Result<Pong>>(new Pong($"pong {envelope.Message.Player}"));
    }
}
