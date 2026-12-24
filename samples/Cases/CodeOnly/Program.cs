using ABox.AppHost;
using ABox.AppHost.Hosts;

return await AppBuilder<DefaultApp>.WithHost(new ConsoleHost(), args)
    .Configure(context => context.AddOperation("greet/hello", (string name) => $"Hello {name}"))
    .Run();
