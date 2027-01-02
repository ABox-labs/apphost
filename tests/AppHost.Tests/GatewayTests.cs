using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;
using ABox.Composition.Installers;
using ABox.Messages;
using ABox.Messages.Behaviours.Hooks;
using ABox.Serialization;
using ABox.Types;
using ABox.Types.Scan;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class GatewayTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Local_sends_reach_the_bus_and_the_stages_of_the_app()
    {
        using ServiceProvider inner = EncapsulatedApp();
        await using DefaultApp app = new AppBuilder<DefaultApp>().UseHost(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services => services.AddGateway(inner)))
            .Create();

        Result<Pong> typed = await app.SendAsync(new Ping("ann"));
        IMessageResult byName = await app.SendAsync(Operation.Of("ping", ("name", "bo")));

        Assert.That(typed.Value, Is.EqualTo(new Pong("pong ann")));
        Assert.That(byName.Value, Is.EqualTo(new Pong("pong bo")));
        Assert.That(inner.GetRequiredService<InnerCalls>().Names, Is.EqualTo(new[] { "ann", "bo" }));
    }

    [Test]
    public async Task A_host_lists_and_runs_the_commands_of_the_app()
    {
        using ServiceProvider inner = EncapsulatedApp();
        StringWriter output = new StringWriter();

        int exit = await new AppBuilder<DefaultApp>().UseHost(new ConsoleHost(output, new StringWriter()))
            .UseRoot(Roots.Tests().Configure(services => services.AddGateway(inner)))
            .Create(["ping", "--name", "bo"]).Completion.WaitAsync(wait);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output.ToString(), Does.Contain("pong bo"));
    }

    [Test]
    public async Task Each_command_has_one_owner()
    {
        using ServiceProvider inner = EncapsulatedApp();
        await using DefaultApp app = new AppBuilder<DefaultApp>().UseHost(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services => services.AddGateway(inner)))
            .Create();

        IMessageResult result = await app.SendAsync(Operation.Of("nope"));

        Assert.That(result.Error?.Code, Is.EqualTo(Errors.NotFound));
        Assert.That(result.Error?.Message, Does.Contain("The operations are: tests/ping."));
        Assert.That(result.Error?.Message, Does.Not.Contain("calc/"));
    }

    [Test]
    public async Task The_stages_of_the_app_still_run_on_its_own_operations()
    {
        using ServiceProvider inner = EncapsulatedApp();
        SwapTests.Seen seen = new SwapTests.Seen();
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator()
                .Configure(services => services.AddSingleton(seen))
                .Configure(services => services.AddGateway(inner)))
            .Create();

        IMessageResult sum = await app.SendAsync(Operation.Of("calc/add", ("a", "1"), ("b", "2")));
        IMessageResult pong = await app.SendAsync(Operation.Of("ping", ("name", "ann")));

        Assert.That(sum.Value, Is.EqualTo(3d));
        Assert.That(seen.Results, Is.EqualTo(new object?[] { 3d }));
        Assert.That(pong.Value, Is.EqualTo(new Pong("pong ann")));
        Assert.That(inner.GetRequiredService<InnerCalls>().Names, Is.EqualTo(new[] { "ann" }));
    }

    [Test]
    public async Task A_handler_of_the_app_that_throws_gives_failed()
    {
        using ServiceProvider inner = EncapsulatedApp();
        await using DefaultApp app = new AppBuilder<DefaultApp>().UseHost(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services => services.AddGateway(inner)))
            .Create();

        Result<Pong> result = await app.SendAsync(new Ping("boom"));

        Assert.That(result.Error?.Code, Is.EqualTo(Errors.Failed));
    }

    [Test]
    public async Task The_web_host_runs_the_commands_of_the_app()
    {
        using ServiceProvider inner = EncapsulatedApp();
        WebHost host = new WebHost();
        await using DefaultApp app = new AppBuilder<DefaultApp>().UseHost(host)
            .UseRoot(Roots.Tests().Configure(services => services.AddGateway(inner)))
            .Create(["--urls", "http://127.0.0.1:0"]);
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        HttpResponseMessage pong = await http.GetAsync("/api/ping?name=bo");

        Assert.That((await pong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString(), Is.EqualTo("pong bo"));
        Assert.That(inner.GetRequiredService<InnerCalls>().Names, Is.EqualTo(new[] { "bo" }));
    }

    [Test]
    public void A_container_without_the_shared_libraries_gives_a_clear_error()
    {
        using ServiceProvider empty = new ServiceCollection().BuildServiceProvider();

        InvalidOperationException? error = Assert.Throws<InvalidOperationException>(() =>
            new AppBuilder<DefaultApp>().UseHost(new LocalHost()).UseRoot(Roots.Tests().Configure(services => services.AddGateway(empty))).Create());

        Assert.That(error!.Message, Does.Contain("ISerializer"));
    }

    private static ServiceProvider EncapsulatedApp()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingleton<InnerCalls>();
        services.AddTypeScan(new TypeScope([typeof(Ping).Assembly], [typeof(Ping).Namespace!], []));
        services.Install<MessagesInstaller>().Install<SerializationInstaller>();
        return services.BuildServiceProvider();
    }
}

public sealed class InnerCalls
{
    public List<string> Names { get; } = [];
}

public sealed class InnerCallLog: AfterHook<Ping>
{
    public override Task AfterAsync(IEnvelope<Ping> envelope, IMessageResult outcome)
    {
        envelope.Services.GetService<InnerCalls>()?.Names.Add(envelope.Message.Name);
        return Task.CompletedTask;
    }
}
