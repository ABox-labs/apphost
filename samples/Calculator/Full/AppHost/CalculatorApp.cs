using ABox.AppHost;
using Calculator.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public class CalculatorApp: App
{
    protected override void Compose(AppComposition app)
    {
        app.Services
            .AddSingleton<Core.Calculator>()
            .AddSingleton<NoteBook>();
        app.AddProvider<CalculatorOperations>()
            .Expose<NotesOperations>();
    }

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
