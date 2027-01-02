using ABox.Composition.Installers;
using ABox.Messages.Envelopes;
using ABox.Messages.Envelopes.Results;
using ABox.Messages.Handlers;
using ABox.Messages.Messages;
using Microsoft.Extensions.DependencyInjection;

namespace Lib;

public sealed class Greeter(Words words) {
    public string Hello(string name) => $"{words.Hello} {name}";
}

public sealed record Welcome(string Name): Command<Welcomed>;

public sealed record Welcomed(string Text);

public sealed class WelcomeHandler(Words words): Handler<Welcome, Welcomed> {
    public override Task<Result<Welcomed>> HandleAsync(IEnvelope<Welcome> envelope) =>
        Task.FromResult<Result<Welcomed>>(new Welcomed($"{words.Hello} {envelope.Message.Name}"));
}

public sealed record Words(string Hello);

public static class Operations {
    public static IReadOnlyDictionary<string, Delegate> All() => new Dictionary<string, Delegate> {
        ["greet/bye"] = (Words words, string name) => $"{words.Hello} and bye {name}",
    };
}

public sealed class LibInstaller: Installer {
    protected override void Install(IServiceCollection services) => services.AddSingleton(new Words("Hello"));
}
