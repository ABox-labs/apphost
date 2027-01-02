using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppHostInstaller: Installer
{
    protected override void Install(IServiceCollection services)
    {
        services.AddLogging();
        services.AddSingleton<OperationCatalog>();
        services.AddSingleton<OperationChannel>();
    }
}
