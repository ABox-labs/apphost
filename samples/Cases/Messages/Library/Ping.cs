namespace PingPong.Features.Rally.Slices.Ping;

using ABox.Messages.Contracts;

// The group root of the manifest is PingPong.Features, so this command is the operation rally/ping.
public sealed record Ping(string Player) : ICommand<Pong>;

public sealed record Pong(string Text) : IResponse;

public sealed class PingHandler : IHandler<Ping, Pong> {
    public TriggerScope? Scope => null;

    public int Priority => 0;

    public Task<Result<Pong>> HandleAsync(IEnvelope<Ping> envelope) =>
        Task.FromResult<Result<Pong>>(new Pong($"pong {envelope.Message.Player}"));
}
