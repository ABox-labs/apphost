using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public abstract partial class AppHost: IDisposable
{
    private readonly object gate = new();
    private readonly ManualResetEventSlim noSends = new(initialState: true);
    private IServiceProvider? services;
    private OperationCatalog? catalog;
    private bool running;
    private bool disposed;
    private int sends;
    private int claimed;

    protected AppHost()
    {
        Channel = new RoutingChannel(this);
    }

    protected string[] Args { get; private set; } = [];

    protected IServiceProvider? Services
    {
        get
        {
            lock(gate)
            {
                return services;
            }
        }
    }

    protected IOperationChannel Channel { get; }

    internal OperationCatalog? Catalog
    {
        get
        {
            lock(gate)
            {
                return catalog;
            }
        }
    }

    public void Dispose()
    {
        lock(gate)
        {
            if(disposed)
            {
                return;
            }
            disposed = true;
            running = false;
        }
        try
        {
            Stop();
        }
        finally
        {
            if(!SendFlow.IsInside)
            {
                noSends.Wait();
            }
            IServiceProvider? ended;
            lock(gate)
            {
                ended = services;
                services = null;
                catalog = null;
            }
            switch(ended)
            {
                case IAsyncDisposable async:
                    async.DisposeAsync().AsTask().GetAwaiter().GetResult();
                    break;
                case IDisposable disposable:
                    disposable.Dispose();
                    break;
            }
            GC.SuppressFinalize(this);
        }
    }

    protected virtual IServiceCollection CreateServices()
    {
        return new ServiceCollection();
    }

    protected abstract void Configure(string[] args);

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    protected virtual IServiceProvider BuildProvider(IServiceCollection services, Func<IServiceCollection, IServiceProvider>? container)
    {
        return container?.Invoke(services) ?? services.BuildServiceProvider();
    }

    protected virtual HostArguments Arguments(string[] args)
    {
        return HostArguments.Read(args);
    }

    protected virtual void Start(IApp app)
    {
    }

    protected virtual void Stop()
    {
    }
}
