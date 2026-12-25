using ABox.AppHost;
using ABox.AppHost.Hosts;
using ABox.Composition;

return await AppBuilder<DefaultApp>.WithHost(new ConsoleHost(), args)
    .UseRoot(new CompositionRoot().Configure(context => context.AddOperation("greet/hello", (string name) => $"Hello {name}")))
    .Run();
