using ABox.AppHost;
using ABox.Composition.Installers;
using Calculator.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public sealed class CalculatorInstaller: Installer
{
    protected override void Install(IServiceCollection services)
    {
        services.AddSingleton<Core.Calculator>();
        services.AddSingleton<NoteBook>();
        services.AddProvider<CalculatorOperations>();
        services.Expose<NotesOperations>();
        services.AddLogging(logs => logs.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace));
    }
}
