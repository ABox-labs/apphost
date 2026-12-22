using ABox.AppHost;

return await AppBuilder.Create(args).Run();

public sealed class Greeter {
    public string Hello(string name) => $"Hello {name}";
}
