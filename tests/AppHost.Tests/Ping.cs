
namespace ABox.AppHost.Tests;

[System.ComponentModel.Description("Answers with pong and the name.")]
public sealed record Ping(string Name): ICommand<Pong>
{
    public static Effect Effect => Effect.Read;
}

public sealed record Pong(string Text): IResponse;

public sealed class PingHandler: IHandler<Ping, Pong>
{
    public TriggerScope? Scope => null;

    public int Priority => 0;

    public Task<Result<Pong>> HandleAsync(IEnvelope<Ping> envelope)
    {
        return envelope.Message.Name == "boom"
            ? throw new InvalidOperationException("boom")
            : Task.FromResult<Result<Pong>>(new Pong($"pong {envelope.Message.Name}"));
    }
}
