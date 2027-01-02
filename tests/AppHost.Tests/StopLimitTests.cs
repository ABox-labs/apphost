using ABox.AppHost.Hosts;

namespace ABox.AppHost.Tests;

public class StopLimitTests
{
    private static readonly TimeSpan enough = TimeSpan.FromSeconds(10);

    [Test]
    public async Task A_send_that_ends_in_the_limit_is_not_cancelled()
    {
        LimitApp app = Run(new LocalHost(), TimeSpan.FromSeconds(8), async ct =>
        {
            await Task.Delay(200, ct);
            return "done";
        });

        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/slow"));
        app.RequestStop(3);

        Assert.That((await send).Value, Is.EqualTo("done"));
        Assert.That(await app.Completion.WaitAsync(enough), Is.EqualTo(3));
    }

    [Test]
    public async Task The_limit_cancels_a_send_and_keeps_the_exit_code()
    {
        LimitApp app = Run(new LocalHost(), TimeSpan.FromMilliseconds(100), async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return "never";
        });

        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/slow"));
        app.RequestStop(3);

        Assert.That(await app.Completion.WaitAsync(enough), Is.EqualTo(3));
        Assert.That((await send).Error?.Code, Is.EqualTo(Errors.NotRunning));
    }

    [Test]
    public async Task A_send_that_ignores_the_cancel_does_not_block_the_stop()
    {
        TaskCompletionSource<string> never = new TaskCompletionSource<string>();
        LimitApp app = Run(new LocalHost(), TimeSpan.FromMilliseconds(100), _ => never.Task);

        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/slow"));
        app.RequestStop();

        Assert.ThrowsAsync<TimeoutException>(() => app.Completion.WaitAsync(enough));
        Assert.That(app.State, Is.EqualTo(AppState.Stopped));
        Assert.That((await send).Error?.Code, Is.EqualTo(Errors.NotRunning));
    }

    [Test]
    public async Task A_handler_that_blocks_its_thread_does_not_block_the_stop()
    {
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        LimitApp app = Run(new LocalHost(), TimeSpan.FromMilliseconds(100), _ =>
        {
            entered.Set();
            release.Wait(enough);
            return Task.FromResult("late");
        });

        Task send = Task.Run(() => app.SendAsync(Operation.Of("app/slow")));
        entered.Wait(enough);
        app.RequestStop();

        Assert.ThrowsAsync<TimeoutException>(() => app.Completion.WaitAsync(TimeSpan.FromSeconds(5)));
        release.Set();
        await send;
    }

    [Test]
    public async Task The_limit_frees_a_request_of_the_web_host()
    {
        WebHost host = new WebHost();
        TaskCompletionSource entered = new TaskCompletionSource();
        TaskCompletionSource<string> never = new TaskCompletionSource<string>();
        LimitApp app = Run(host, TimeSpan.FromMilliseconds(200), _ =>
        {
            entered.SetResult();
            return never.Task;
        }, "--urls", "http://127.0.0.1:0");
        using HttpClient client = new HttpClient();

        Task<HttpResponseMessage> request = client.PostAsync(new Uri($"{host.Urls[0]}/api/app/slow"), null);
        await entered.Task.WaitAsync(enough);
        app.RequestStop();

        Assert.ThrowsAsync<TimeoutException>(() => app.Completion.WaitAsync(enough));
        using HttpResponseMessage response = await request;
        Assert.That(response.IsSuccessStatusCode, Is.False);
    }

    private static LimitApp Run(Host host, TimeSpan limit, Func<CancellationToken, Task<string>> slow, params string[] args)
    {
        return new AppBuilder<LimitApp>().UseHost(host)
            .WithApp(() => new LimitApp(limit))
            .UseRoot(Roots.Tests().Configure(services => services.AddOperation("app/slow", slow)))
            .Create(args);
    }

    private sealed class LimitApp(TimeSpan limit): App
    {
        protected override TimeSpan StopLimit => limit;
    }
}
