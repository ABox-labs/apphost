using ABox.AppHost;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

return await AppBuilder.Create(args);

public sealed class Greeter(Words words) {
    public string Hello(string name) => $"{words.Hello} {name}";
}

public sealed record Words(string Hello);

public sealed class AppInstaller: Installer {
    protected override void Install(IServiceCollection services) => services.AddSingleton(new Words("Hello"));
}
