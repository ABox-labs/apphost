using ABox.AppHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public class CalculatorApp: App
{
    protected override void OnStart()
    {
        Log("started");
    }

    protected override void OnStop()
    {
        Log("stopped");
    }

    private void Log(string state)
    {
        Services?.GetService<ILogger<CalculatorApp>>()?.LogInformation("The calculator app {State}.", state);
    }
}
