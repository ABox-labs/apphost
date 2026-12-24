using ABox.AppHost;
using Calculator.Full;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

return await AppBuilder<CalculatorApp>.Create(args)
    .Configure(context => context.Services.AddLogging(logs => logs.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace)))
    .Run();
