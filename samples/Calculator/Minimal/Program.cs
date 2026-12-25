using ABox.AppHost;
using ABox.Composition;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

return await AppBuilder.Create(args)
    .UseRoot(new CompositionRoot()
        .Detect()
        .Configure(context => context.Services.AddLogging(logs => logs.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace))))
    .Run();
