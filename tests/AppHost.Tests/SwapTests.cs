using ABox.AppHost.Hosts;
using ABox.Composition.Autofac;
using ABox.Messages.Behaviours.Hooks;
using ABox.Messages.Behaviours.Validators;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

public class SwapTests
{
    [Test]
    public async Task Another_container_builds_the_services()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseContainer(new AutofacBridge())
            .Create();

        IMessageResult result = await app.SendAsync(Operation.Of("calc/add", ("a", "1"), ("b", "1")));

        Assert.That(app.Provider, Is.TypeOf<AutofacServiceProvider>());
        Assert.That(result.Value, Is.EqualTo(2d));
    }

    [Test]
    public async Task The_bridge_gives_the_functions_of_its_container()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseContainer(new AutofacBridge(container => container.RegisterInstance(new Counter { Value = 7 })))
            .Create();

        Assert.That(app.Provider, Is.TypeOf<AutofacServiceProvider>());
        Assert.That(app.Provider.GetRequiredService<Counter>().Value, Is.EqualTo(7));
    }

    [Test]
    public async Task The_web_host_uses_the_container_of_the_builder()
    {
        WebHost host = new WebHost();
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(host)
            .UseContainer(new AutofacBridge())
            .Create(["--urls", "http://127.0.0.1:0"]);
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        Assert.That(app.Provider, Is.TypeOf<AutofacServiceProvider>());
        Assert.That(await http.GetStringAsync("/api/ping?name=bo"), Is.EqualTo("""{"text":"pong bo"}"""));
    }

    [Test]
    public async Task A_host_can_give_its_own_scope()
    {
        ScopeHost host = new ScopeHost();
        await using ProbeApp app = ProbeApp.On(host)
            .UseRoot(Roots.Calculator()
                .Configure(context => context.Services.AddScoped<Counter>())
                .Configure(context => context.AddOperation("count/next", (Counter counter) => ++counter.Value)))
            .Create();
        using IServiceScope scope = app.Provider.CreateScope();

        await host.SendIn(scope.ServiceProvider, Operation.Of("count/next"));
        IMessageResult second = await host.SendIn(scope.ServiceProvider, Operation.Of("count/next"));
        IMessageResult own = await app.SendAsync(Operation.Of("count/next"));

        Assert.That(second.Value, Is.EqualTo(2));
        Assert.That(own.Value, Is.EqualTo(1));
    }

    [Test]
    public async Task The_app_can_remove_the_default_provider()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).UseRoot(Roots.Calculator().Configure(context => context.WithoutMessageIntegration())).Create();

        IMessageResult ping = await app.SendAsync(Operation.Of("ping", ("name", "bo")));
        IMessageResult typed = await app.SendAsync((object)new Ping("bo"));
        IMessageResult add = await app.SendAsync(Operation.Of("calc/add", ("a", "1"), ("b", "2")));

        Assert.That(ping.Error?.Code, Is.EqualTo(Errors.NotFound));
        Assert.That(typed.Error?.Code, Is.EqualTo(Errors.NotExposed));
        Assert.That(add.Value, Is.EqualTo(3d));
    }

    [Test]
    public async Task A_validation_stage_rejects_and_an_after_stage_sees_each_result()
    {
        Seen after = new Seen();
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(context => context.Services
                .AddSingleton(new NoNegative(on: true))
                .AddSingleton(after)))
            .Create();

        IMessageResult rejected = await app.SendAsync(Operation.Of("calc/add", ("a", "-1"), ("b", "1")));
        IMessageResult passed = await app.SendAsync(Operation.Of("calc/add", ("a", "1"), ("b", "1")));

        Assert.That(rejected.Error?.Code, Is.EqualTo("calc.negative"));
        Assert.That(passed.Value, Is.EqualTo(2d));
        Assert.That(after.Results, Is.EqualTo(new object?[] { "calc.negative", 2d }));
    }

    private sealed class Counter
    {
        public int Value { get; set; }
    }

    private sealed class ScopeHost: Host
    {
        protected override void Configure(string[] args)
        {
        }

        public Task<IMessageResult> SendIn(IServiceProvider scope, Operation operation)
        {
            return Channel.SendAsync(operation, default, scope);
        }
    }

    public sealed class NoNegative(bool on = false): Validator<OperationCall>
    {
        public override Error? Validate(IEnvelope<OperationCall> envelope)
        {
            return on && envelope.Message.Name == "calc/add" && envelope.Message.Values["a"] is double a && a < 0
                ? new Error("calc.negative", "The calculator takes no negative numbers.")
                : null;
        }
    }

    public sealed class Seen: AfterHook<OperationCall>
    {
        public List<object?> Results { get; } = [];

        public override Task AfterAsync(IEnvelope<OperationCall> envelope, IMessageResult outcome)
        {
            Results.Add(outcome.Error?.Code ?? outcome.Value);
            return Task.CompletedTask;
        }
    }
}
