using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppHostInstaller: Installer
{
    protected override void Install(InstallContext context)
    {
        context.Services.AddLogging();
        context.Single<OperationCatalog>();
        context.Single<OperationChannel>();
    }
}
