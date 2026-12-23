using ABox.AppHost.Hosts;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StartStopTests
{
    private readonly List<string> steps = [];

    [Test]
    public void OnStart_runs_before_the_transport_opens_and_OnStop_before_it_closes()
    {
        StepApp app = Builder(new StepHost(steps)).Run();
        app.Stop();

        Assert.That(steps, Is.EqualTo(["OnStart", "open", "OnStop", "close", "dispose"]));
    }

    [Test]
    public async Task OnStart_can_send()
    {
        StepApp made = new StepApp([]) { Sends = Operation.Of("app/ping") };
        await using StepApp app = Builder(new LocalHost()).WithApp(() => made).AddOperation("app/ping", () => "pong").Run();

        Assert.That((await app.Sent!).Value, Is.EqualTo("pong"));
    }

    [Test]
    public void A_transport_that_does_not_open_closes_and_the_container_ends()
    {
        AppBuilder<StepApp> builder = Builder(new StepHost(steps, fails: true));

        Assert.Throws<IOException>(() => builder.Run());
        Assert.That(steps, Is.EqualTo(["OnStart", "open", "close", "dispose"]));
    }

    [Test]
    public void An_error_in_OnStart_opens_no_transport_and_the_container_ends()
    {
        AppBuilder<StepApp> builder = Builder(new StepHost(steps)).WithApp(() => new StepApp(steps) { Fails = true });

        Assert.Throws<InvalidDataException>(() => builder.Run());
        Assert.That(steps, Is.EqualTo(["OnStart", "dispose"]));
    }

    [Test]
    public async Task The_web_host_keeps_the_container_until_the_sends_end()
    {
        TaskCompletionSource started = new TaskCompletionSource();
        StepApp app = AppBuilder<StepApp>.WithHost(new WebHost(), ["--urls", "http://127.0.0.1:0"])
            .WithApp(() => new StepApp(steps))
            .WithServices(services => services.AddSingleton(_ => new Ending(steps)))
            .AddOperation("app/slow", async (Ending ending) =>
            {
                started.SetResult();
                await Task.Delay(300);
                return ending.Ended;
            })
            .Run();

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
        Builder(new LocalHost()).WithApp(() => app).Run().Stop();

        Assert.Throws<InvalidOperationException>(() => Builder(new LocalHost()).WithApp(() => app).Run());
    }

    private AppBuilder<StepApp> Builder(AppHost host)
    {
        return AppBuilder<StepApp>.WithHost(host)
            .WithApp(() => new StepApp(steps))
            .WithServices(services => services.AddSingleton(_ => new Ending(steps)));
    }

    private sealed class StepApp(List<string> steps): App
    {
        public bool Fails { get; init; }

        public Operation? Sends { get; init; }

        public Task<IMessageResult>? Sent { get; private set; }

        protected override void OnStart()
        {
            Services!.GetRequiredService<Ending>();
            steps.Add("OnStart");
            Sent = Sends is null ? null : SendAsync(Sends);
            if(Fails)
            {
                throw new InvalidDataException();
            }
        }

        protected override void OnStop()
        {
            steps.Add("OnStop");
        }
    }

    private sealed class StepHost(List<string> steps, bool fails = false): AppHost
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
