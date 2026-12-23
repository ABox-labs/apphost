using ABox.AppHost;
using ABox.AppHost.Hosts;

return await AppBuilder<DefaultApp>.WithHost(new ConsoleHost(), args)
    .AddOperation("greet/hello", (string name) => $"Hello {name}")
    .Run();
