using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed class AppRun(AppHost host, IServiceProvider services)
{
    private bool opened;

    public IServiceProvider Services => services;

    public OperationChannel? Channel { get; private set; }

    public void Prepare()
    {
        Channel = services.GetRequiredService<OperationChannel>();
        Channel.CheckStart();
        host.Attach(Channel, services);
    }

    public void Open(IApp app)
    {
        opened = true;
        host.Open(app);
    }

    public Exception? Close()
    {
        Exception? error = null;
        Channel?.Close();
        if(opened)
        {
            Try(host.Close, ref error);
        }
        Channel?.WaitForSends();
        Try(DisposeServices, ref error);
        return error;
    }

    private static void Try(Action step, ref Exception? error)
    {
        try
        {
            step();
        }
        catch(Exception e)
        {
            error ??= e;
        }
    }

    private void DisposeServices()
    {
        switch(services)
        {
            case IAsyncDisposable async:
                async.DisposeAsync().AsTask().GetAwaiter().GetResult();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }
}
