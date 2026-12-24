using ABox.AppHost;
using ABox.Composition.Installers;

return await AppBuilder.Create(args).Run();

public sealed class Greeter(Words words) {
    public string Hello(string name) => $"{words.Hello} {name}";
}

public sealed record Words(string Hello);

public sealed class AppInstaller: Installer {
    protected override void Install(InstallContext context) => context.Single(new Words("Hello"));
}
