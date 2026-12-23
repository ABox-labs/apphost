using ABox.AppHost;
using Calculator.Full;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

return await AppBuilder<CalculatorApp>.Create(args)
    .WithServices(services => services.AddLogging(logs => logs.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace)))
    .Run();
