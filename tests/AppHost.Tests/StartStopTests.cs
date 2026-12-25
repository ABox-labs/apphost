using ABox.AppHost.Hosts;
using ABox.Composition;
using ABox.Composition.Installers;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StartStopTests
{
    private readonly List<string> steps = [];

    [Test]
    public void OnStart_runs_before_the_transport_opens_and_OnStop_before_it_closes()
    {
        StepApp app = Builder(new StepHost(steps)).Create();
        app.Stop();

        Assert.That(steps, Is.EqualTo(["OnStart", "open", "OnStop", "close", "dispose"]));
    }

    [Test]
    public async Task OnStart_can_send()
    {
        StepApp made = new StepApp([]) { Sends = Operation.Of("app/ping") };
        await using StepApp app = Builder(new LocalHost(), context => context.AddOperation("app/ping", () => "pong")).WithApp(() => made).Create();

        Assert.That((await app.Sent!).Value, Is.EqualTo("pong"));
    }

    [Test]
    public void A_transport_that_does_not_open_closes_and_the_container_ends()
    {
        AppBuilder<StepApp> builder = Builder(new StepHost(steps, fails: true));

        Assert.Throws<IOException>(() => builder.Create());
        Assert.That(steps, Is.EqualTo(["OnStart", "open", "close", "dispose"]));
    }

    [Test]
    public void An_error_in_OnStart_opens_no_transport_and_the_container_ends()
    {
        AppBuilder<StepApp> builder = Builder(new StepHost(steps)).WithApp(() => new StepApp(steps) { Fails = true });

        Assert.Throws<InvalidDataException>(() => builder.Create());
        Assert.That(steps, Is.EqualTo(["OnStart", "dispose"]));
    }

    [Test]
    public async Task The_web_host_keeps_the_container_until_the_sends_end()
    {
        TaskCompletionSource started = new TaskCompletionSource();
        StepApp app = new AppBuilder<StepApp>().UseHost(new WebHost())
            .WithApp(() => new StepApp(steps))
            .UseRoot(Roots.Tests()
                .Configure(context => context.Services.AddSingleton(_ => new Ending(steps)))
                .Configure(context => context.AddOperation("app/slow", async (Ending ending) =>
            {
                started.SetResult();
                await Task.Delay(300);
                return ending.Ended;
            })))
            .Create(["--urls", "http://127.0.0.1:0"]);

        Task<IMessageResult> send = app.SendAsync(Operation.Of("app/slow"));
        await started.Task;
        app.Stop();

        Assert.That((await send).Value, Is.False);
        Assert.That(steps, Is.EqualTo(["OnStart", "OnStop", "dispose"]));
    }

    [Test]
    public void An_app_is_for_one_builder()
    {
        StepApp app = new StepApp(steps);
        Builder(new LocalHost()).WithApp(() => app).Create().Stop();

        Assert.Throws<InvalidOperationException>(() => Builder(new LocalHost()).WithApp(() => app).Create());
    }

    [Test]
    public void The_app_runs_only_after_the_transport_opens()
    {
        StepApp app = Builder(new StepHost(steps)).Create();

        Assert.That(app.StartState, Is.EqualTo(AppState.Starting));
        Assert.That(app.State, Is.EqualTo(AppState.Running));
        app.Stop();
        Assert.That(app.State, Is.EqualTo(AppState.Stopped));
    }

    [Test]
    public async Task A_stop_request_of_another_thread_in_the_start_waits_for_the_transport()
    {
        StepApp made = new StepApp(steps) { Starting = app => Task.Run(() => app.RequestStop(3)).Wait() };
        StepApp app = Builder(new StepHost(steps)).WithApp(() => made).Create();

        Assert.That(await app, Is.EqualTo(3));
        Assert.That(steps, Is.EqualTo(["OnStart", "open", "OnStop", "close", "dispose"]));
    }

    [Test]
    public async Task Many_stops_at_the_same_time_stop_one_time()
    {
        StepApp app = Builder(new StepHost(steps)).Create();

        await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() => app.Stop(4))));

        Assert.That(await app, Is.EqualTo(4));
        Assert.That(steps, Is.EqualTo(["OnStart", "open", "OnStop", "close", "dispose"]));
    }

    [Test]
    public async Task A_stop_in_OnStop_does_not_wait_for_itself()
    {
        StepApp made = new StepApp(steps) { Stopping = app => app.Stop(9) };
        StepApp app = Builder(new StepHost(steps)).WithApp(() => made).Create();
        app.RequestStop(2);

        Assert.That(await app.Completion.WaitAsync(TimeSpan.FromSeconds(10)), Is.EqualTo(2));
    }

    private AppBuilder<StepApp> Builder(Host host, params Action<InstallContext>[] configure)
    {
        CompositionRoot root = Roots.Tests().Configure(context => context.Services.AddSingleton(_ => new Ending(steps)));
        foreach(Action<InstallContext> step in configure)
        {
            root.Configure(step);
        }
        return new AppBuilder<StepApp>().UseHost(host).WithApp(() => new StepApp(steps)).UseRoot(root);
    }

    private sealed class StepApp(List<string> steps): App
    {
        public bool Fails { get; init; }

        public Operation? Sends { get; init; }

        public Action<App>? Starting { get; init; }

        public Action<App>? Stopping { get; init; }

        public Task<IMessageResult>? Sent { get; private set; }

        public AppState StartState { get; private set; }

        protected override void OnStart()
        {
            Services!.GetRequiredService<Ending>();
            steps.Add("OnStart");
            StartState = State;
            Starting?.Invoke(this);
            Sent = Sends is null ? null : SendAsync(Sends);
            if(Fails)
            {
                throw new InvalidDataException();
            }
        }

        protected override void OnStop()
        {
            steps.Add("OnStop");
            Stopping?.Invoke(this);
        }
    }

    private sealed class StepHost(List<string> steps, bool fails = false): Host
    {
        protected override void Configure(string[] args)
        {
        }

        protected override void Start(IApp app)
        {
            steps.Add("open");
            if(fails)
            {
                throw new IOException();
            }
        }

        protected override void Stop()
        {
            steps.Add("close");
        }
    }

    private sealed class Ending(List<string> steps): IDisposable
    {
        public bool Ended { get; private set; }

        public void Dispose()
        {
            Ended = true;
            steps.Add("dispose");
        }
    }
}
