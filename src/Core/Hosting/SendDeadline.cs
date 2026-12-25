namespace ABox.AppHost;

internal sealed class SendDeadline
{
    private static readonly TimeSpan longestGrace = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource cancel = new();
    private readonly CancellationTokenSource leave = new();
    private int left;

    public CancellationToken Cancelled => cancel.Token;

    public void Start(TimeSpan limit)
    {
        cancel.CancelAfter(limit);
        if(limit != Timeout.InfiniteTimeSpan)
        {
            leave.CancelAfter(limit + (limit < longestGrace ? limit : longestGrace));
        }
    }

    public async Task<IMessageResult> WaitAsync(Task<IMessageResult> send)
    {
        try
        {
            return await send.WaitAsync(leave.Token).ConfigureAwait(false);
        }
        finally
        {
            if(!send.IsCompleted)
            {
                Interlocked.Increment(ref left);
            }
        }
    }

    public void WaitFor(CountdownEvent sends)
    {
        try
        {
            sends.Wait(leave.Token);
        }
        catch(OperationCanceledException)
        {
        }
        if(Volatile.Read(ref left) > 0 || !sends.IsSet)
        {
            throw new TimeoutException("A send did not end after the stop limit. The app disposed its container while the send ran.");
        }
    }
}
