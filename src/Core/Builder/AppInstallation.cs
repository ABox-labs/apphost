using ABox.Composition;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppInstallation
{
    private readonly CompositionRoot root;
    private readonly Action<InstallContext> addApp;
    private IServiceCollection? target;
    private bool rejectsContainer;
    private bool foundContainer;

    public AppInstallation(CompositionRoot root, Action<InstallContext> addApp)
    {
        this.root = root.Install<AppHostInstaller>().Configure(AddTo);
        this.addApp = addApp;
    }

    public void RejectContainer()
    {
        rejectsContainer = true;
        try
        {
            root.Build().Dispose();
        }
        catch(InvalidOperationException) when(!foundContainer)
        {
        }
        finally
        {
            rejectsContainer = false;
        }
    }

    public void InstallTo(IServiceCollection services)
    {
        target = services;
        root.InstallTo(services);
        target = null;
    }

    private void AddTo(InstallContext context)
    {
        if(rejectsContainer)
        {
            foundContainer = true;
            throw new InvalidOperationException(
                "The root of UseRoot has its own container, and AppHost cannot use it. Select the container with UseContainer of the AppBuilder.");
        }
        if(ReferenceEquals(context.Services, target))
        {
            addApp(context);
        }
    }
}
