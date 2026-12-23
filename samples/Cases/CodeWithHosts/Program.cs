using ABox.AppHost;

return await AppBuilder.Create(args)
    .AddProvider<Greetings>()
    .Run();

internal sealed class Greetings: IOperationProvider
{
    public void Describe(OperationSet set)
    {
        set
        .Add("greet/hello", "Greets a person.", (string name) => $"Hello {name}")
        .Add("greet/bye", (string name) => $"Bye {name}");
    }
}
