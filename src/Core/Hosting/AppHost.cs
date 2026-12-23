using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public abstract class AppHost
{
    private IOperationChannel? channel;
    private bool claimed;

    protected string[] Args { get; private set; } = [];

    protected IServiceProvider? Services { get; private set; }

    protected IOperationChannel Channel => channel ?? throw new InvalidOperationException($"{GetType().Name} has no channel before Start.");

    protected abstract void Configure(string[] args);

    protected virtual HostArguments Arguments(string[] args)
    {
        return HostArguments.Read(args);
    }

    protected virtual IServiceCollection CreateServices()
    {
        return new ServiceCollection();
    }

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    protected virtual IServiceProvider BuildProvider(IServiceCollection services, Func<IServiceCollection, IServiceProvider>? container)
    {
        return container?.Invoke(services) ?? services.BuildServiceProvider();
    }

    protected virtual void Start(IApp app)
    {
    }

    protected virtual void Stop()
    {
    }

    internal void Claim()
    {
        if(Interlocked.Exchange(ref claimed, true))
        {
            throw new InvalidOperationException($"{GetType().Name} is for one app only. Give a new host to each AppBuilder.");
        }
    }

    internal HostArguments ReadArguments()
    {
        return Arguments(Args);
    }

    internal IServiceCollection NewServices()
    {
        return CreateServices();
    }

    internal void UseArgs(string[] args)
    {
        Args = args ?? throw new ArgumentNullException(nameof(args));
        Configure(Args);
    }

    internal void AddServices(IServiceCollection services)
    {
        ConfigureServices(services);
    }

    internal IServiceProvider NewProvider(IServiceCollection services, Func<IServiceCollection, IServiceProvider>? container)
    {
        return BuildProvider(services, container);
    }

    internal void Attach(IOperationChannel operations, IServiceProvider services)
    {
        channel = operations;
        Services = services;
    }

    internal void Open(IApp app)
    {
        try
        {
            Start(app);
        }
        catch
        {
            Steps.RunAll(Close);
            throw;
        }
    }

    internal void Close()
    {
        Stop();
        Services = null;
    }
}
