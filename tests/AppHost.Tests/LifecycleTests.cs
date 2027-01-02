namespace ABox.AppHost.Tests;

public class LifecycleTests
{
    [Test]
    public async Task Stop_gives_the_exit_code_to_Completion()
    {
        ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        app.Stop(4);

        Assert.That(app.State, Is.EqualTo(AppState.Stopped));
        Assert.That(await app, Is.EqualTo(4));
    }

    [Test]
    public async Task RequestStop_in_an_operation_stops_the_app_with_its_code()
    {
        ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(services => services.AddOperation("app/quit", (IApp control, int code) => control.RequestStop(code))))
            .Create();

        IMessageResult result = await app.SendAsync(Operation.Of("app/quit", ("code", "3")));

        Assert.That(result.Error, Is.Null);
        Assert.That(await app.Completion.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(3));
    }

    [Test]
    public async Task RequestStop_returns_before_the_end_of_the_app()
    {
        TaskCompletionSource gate = new TaskCompletionSource();
        ProbeApp app = ProbeApp.On(new LocalHost()).UseRoot(Roots.Calculator().Configure(services => services.AddOperation("app/wait", () => gate.Task))).Create();
        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/wait"));

        app.RequestStop(3);
        app.RequestStop(4);
        bool ended = app.Completion.IsCompleted;
        gate.SetResult();
        await send;

        Assert.That(ended, Is.False);
        Assert.That(await app.Completion.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(3));
    }

    [Test]
    public async Task IApp_in_the_container_is_the_app()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        Assert.That(app.Provider.GetService(typeof(IApp)), Is.SameAs(app));
    }

    [Test]
    public async Task Stop_in_a_send_does_not_wait_for_itself()
    {
        ProbeApp? app = null;
        app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(services => services.AddOperation("app/stop", () => app!.Stop(5))))
            .Create();

        IMessageResult result = await app.SendAsync(Operation.Of("app/stop")).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(result.Error, Is.Null);
        Assert.That(await app.Completion.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(5));
    }

    [Test]
    public async Task The_stop_waits_for_the_sends_that_run()
    {
        TaskCompletionSource started = new TaskCompletionSource();
        ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(services => services.AddOperation("app/slow", async () =>
            {
                started.SetResult();
                await Task.Delay(200);
                return "done";
            })))
            .Create();

        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/slow"));
        await started.Task;
        app.Stop();

        Assert.That(send.IsCompleted, Is.True);
        Assert.That((await send).Value, Is.EqualTo("done"));
    }

    [Test]
    public void A_host_is_for_one_app()
    {
        LocalHost host = new LocalHost();
        ProbeApp.On(host).Create().Stop();

        Assert.Throws<InvalidOperationException>(() => ProbeApp.On(host).Create());
    }

    [Test]
    public async Task A_stop_request_in_OnStart_runs_after_Create()
    {
        StopsAtStart app = new AppBuilder<StopsAtStart>().UseHost(new LocalHost()).Create();

        Assert.That(await app.Completion.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(7));
    }

    [Test]
    public async Task A_stop_posts_to_the_app_thread_when_the_app_has_one()
    {
        SingleThread thread = new SingleThread();
        ProbeApp app = await thread.Run(() => ProbeApp.On(new LocalHost()).Create());

        int code = await Task.Run(() =>
        {
            app.Stop(2);
            return app.Completion;
        });

        Assert.That(code, Is.EqualTo(2));
        Assert.That(thread.Ran, Is.GreaterThan(1));
    }

    private sealed class StopsAtStart: App
    {
        protected override void OnStart()
        {
            Stop(7);
        }
    }

    private sealed class SingleThread: SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback, object?)> queue = [];

        public SingleThread()
        {
            Thread thread = new Thread(() =>
            {
                SetSynchronizationContext(this);
                foreach((SendOrPostCallback? callback, object? state) in queue.GetConsumingEnumerable())
                {
                    Ran++;
                    callback(state);
                }
            })
            { IsBackground = true };
            thread.Start();
        }

        public int Ran { get; private set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            queue.Add((d, state));
        }

        public Task<T> Run<T>(Func<T> work)
        {
            TaskCompletionSource<T> done = new TaskCompletionSource<T>();
            Post(_ => done.SetResult(work()), null);
            return done.Task;
        }
    }
}
