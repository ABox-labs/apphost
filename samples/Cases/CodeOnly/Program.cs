using ABox.AppHost;
using ABox.AppHost.Hosts;

// No manifest: the code selects the host and adds the operations.
return await AppBuilder<DefaultApp>.WithHost(new ConsoleHost(), args)
    .AddOperation("greet/hello", (string name) => $"Hello {name}")
    .Run();
