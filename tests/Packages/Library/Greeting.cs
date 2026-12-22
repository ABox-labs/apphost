using ABox.Messages.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Lib;

// A plain class, that the manifest exposes.
public sealed class Greeter(Words words) {
    public string Hello(string name) => $"{words.Hello} {name}";
}

// A command, that the type scan finds.
public sealed record Welcome(string Name) : ICommand<Welcomed>;

public sealed record Welcomed(string Text) : IResponse;

public sealed class WelcomeHandler(Words words) : IHandler<Welcome, Welcomed> {
    public TriggerScope? Scope => null;

    public int Priority => 0;

    public Task<Result<Welcomed>> HandleAsync(IEnvelope<Welcome> envelope) =>
        Task.FromResult<Result<Welcomed>>(new Welcomed($"{words.Hello} {envelope.Message.Name}"));
}

public sealed record Words(string Hello);

public static class Setup {
    public static IServiceCollection AddLib(this IServiceCollection services) => services.AddSingleton(new Words("Hello"));
}
