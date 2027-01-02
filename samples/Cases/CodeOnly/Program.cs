using ABox.AppHost;
using ABox.AppHost.Hosts;
using ABox.Composition;

return await new AppBuilder<DefaultApp>()
    .UseHost(new ConsoleHost())
    .UseRoot(new CompositionRoot().Configure(services => services.AddOperation("greet/hello", (string name) => $"Hello {name}")))
    .Create(args);
