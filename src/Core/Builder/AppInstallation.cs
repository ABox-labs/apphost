using ABox.Composition;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppInstallation
{
    private readonly CompositionRoot root;
    private readonly Action<InstallContext> addApp;
    private IServiceCollection? target;

    public AppInstallation(CompositionRoot root, Action<InstallContext> addApp)
    {
        this.root = root.Install<AppHostInstaller>().Configure(AddTo);
        this.addApp = addApp;
    }

    public void InstallTo(IServiceCollection services)
    {
        target = services;
        root.InstallTo(services);
        target = null;
    }

    private void AddTo(InstallContext context)
    {
        if(ReferenceEquals(context.Services, target))
        {
            addApp(context);
        }
    }
}
