using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ABox.AppHost.Hosts;

internal sealed class NoConsoleLifetime: IHostLifetime
{
    public Task WaitForStartAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

internal sealed class FunctionFactory(Func<IServiceCollection, IServiceProvider> build): IServiceProviderFactory<IServiceCollection>
{
    public IServiceCollection CreateBuilder(IServiceCollection services)
    {
        return services;
    }

    public IServiceProvider CreateServiceProvider(IServiceCollection containerBuilder)
    {
        return build(containerBuilder);
    }
}
