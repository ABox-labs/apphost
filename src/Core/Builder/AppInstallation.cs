using ABox.Composition;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppInstallation
{
    private readonly CompositionRoot root;
    private readonly Action<IServiceCollection> addApp;
    private IServiceCollection? target;

    public AppInstallation(CompositionRoot root, Action<IServiceCollection> addApp)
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

    private void AddTo(IServiceCollection services)
    {
        if(ReferenceEquals(services, target))
        {
            addApp(services);
        }
    }
}
