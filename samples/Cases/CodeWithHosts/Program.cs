using ABox.AppHost;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

return await AppBuilder.Create(args);

internal sealed class GreetingsInstaller: Installer
{
    protected override void Install(IServiceCollection services)
    {
        services.AddProvider<Greetings>();
    }
}

internal sealed class Greetings: IOperationProvider
{
    public void Describe(OperationSet set)
    {
        set
        .Add("greet/hello", "Greets a person.", (string name) => $"Hello {name}")
        .Add("greet/bye", (string name) => $"Bye {name}");
    }
}
