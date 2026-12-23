using ABox.AppHost;

// The manifest gives only the hosts. The code gives the provider.
return await AppBuilder.Create(args)
    .AddProvider<Greetings>()
    .Run();

sealed class Greetings : IOperationProvider {
    public void Describe(OperationSet set) => set
        .Add("greet/hello", "Greets a person.", (string name) => $"Hello {name}")
        .Add("greet/bye", (string name) => $"Bye {name}");
}
