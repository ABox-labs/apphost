using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ABox.AppHost.Hosts;

public class WebHost: AppHost
{
    private WebApplicationBuilder? builder;
    private WebApplication? web;
    private StopSignals? signals;
    private CancellationTokenRegistration stopping;

    protected override void Configure(string[] args)
    {
        builder = WebApplication.CreateBuilder(args);
        builder.Services.AddSingleton<IHostLifetime, NoConsoleLifetime>();
    }

    protected virtual string Prefix => "/api";

    public IReadOnlyList<string> Urls =>
        web?.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.ToList() ?? [];

    protected override IServiceCollection CreateServices()
    {
        return builder?.Services ?? throw new InvalidOperationException($"{GetType().Name} has no services. Run it with an AppBuilder.");
    }

    protected override IServiceProvider BuildProvider(IServiceCollection services, Func<IServiceCollection, IServiceProvider>? container)
    {
        WebApplicationBuilder built = builder ?? throw new InvalidOperationException($"{GetType().Name} has no services. Run it with an AppBuilder.");
        if(container is not null)
        {
            built.Host.UseServiceProviderFactory(new FunctionFactory(container));
        }
        web = built.Build();
        builder = null;
        return web.Services;
    }

    protected override void Start(IApp app)
    {
        OperationEndpoints.Map(web!, Prefix, Channel);
        web!.StartAsync().GetAwaiter().GetResult();
        stopping = web.Lifetime.ApplicationStopping.Register(() => app.RequestStop());
        signals = StopSignals.Listen(() => app.RequestStop());
    }

    protected override void Stop()
    {
        signals?.Dispose();
        stopping.Dispose();
        if(web is { } running)
        {
            web = null;
            running.StopAsync().GetAwaiter().GetResult();
            (running.Environment.ContentRootFileProvider as IDisposable)?.Dispose();
        }
    }
}
