using ABox.AppHost;
using ABox.Composition.Installers;

return await AppBuilder.Run(args);

internal sealed class GreetingsInstaller: Installer
{
    protected override void Install(InstallContext context)
    {
        context.AddProvider<Greetings>();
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
