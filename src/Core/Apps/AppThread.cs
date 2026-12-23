namespace ABox.AppHost;

internal sealed class AppThread(SynchronizationContext? context)
{
    public bool IsCurrent => context is not null && SynchronizationContext.Current == context;

    public void Post(Action work)
    {
        using AsyncFlowControl noFlow = ExecutionContext.SuppressFlow();
        if(context is null)
        {
            ThreadPool.UnsafeQueueUserWorkItem(_ => work(), null);
        }
        else
        {
            context.Post(_ => work(), null);
        }
    }
}
