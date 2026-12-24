using ABox.Composition.Installers;
using ABox.Messages;
using ABox.Serialization;
using ABox.TypeScan;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppHostInstaller: Installer
{
    protected override void Install(InstallContext context)
    {
        context.Install<MessagesInstaller>();
        context.Services.AddLogging();
        context.Services.AddSerializer(context.Services.Select(d => d.IsKeyedService ? null : d.ImplementationInstance).OfType<TypesOf>().Last());
        context.Single<OperationCatalog>();
        context.Single<OperationChannel>();
    }
}
