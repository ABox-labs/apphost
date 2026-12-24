using ABox.AppHost;
using ABox.Composition.Installers;
using Calculator.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public class CalculatorApp: App
{
    protected override void Compose(InstallContext context)
    {
        context.Single<Core.Calculator>();
        context.Single<NoteBook>();
        context.AddProvider<CalculatorOperations>();
        context.Expose<NotesOperations>();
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
