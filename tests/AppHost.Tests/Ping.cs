namespace ABox.AppHost.Tests;

[System.ComponentModel.Description("Answers with pong and the name.")]
public sealed record Ping(string Name): Command<Pong>
{
    public override Effect Effect => Effect.Read;
}

public sealed record Pong(string Text);

public sealed class PingHandler: Handler<Ping, Pong>
{
    public override Task<Result<Pong>> HandleAsync(IEnvelope<Ping> envelope)
    {
        return envelope.Message.Name == "boom"
            ? throw new InvalidOperationException("boom")
            : Task.FromResult<Result<Pong>>(new Pong($"pong {envelope.Message.Name}"));
    }
}
