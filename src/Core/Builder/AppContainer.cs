using ABox.Composition;
using ABox.Composition.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

internal static class AppContainer
{
    public static IServiceProvider Build(IServiceCollection installed, ContainerBridge bridge)
    {
        return new CompositionRoot()
            .Configure(services => services.Add(installed))
            .Build(bridge)
            .Services;
    }
}
