using ABox.AppHost;
using ABox.Composition.Installers;
using Calculator.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Calculator.Full;

public sealed class CalculatorInstaller: Installer
{
    protected override void Install(InstallContext context)
    {
        context.Single<Core.Calculator>();
        context.Single<NoteBook>();
        context.AddProvider<CalculatorOperations>();
        context.Expose<NotesOperations>();
        context.Services.AddLogging(logs => logs.AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace));
    }
}
