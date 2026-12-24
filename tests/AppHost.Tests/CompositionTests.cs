using ABox.AppHost.Hosts;
using ABox.Composition.Installers;
using ABox.Composition.Scopes;
using ABox.Messages;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class CompositionTests
{
    [Test]
    public async Task The_installer_of_the_app_is_detected()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Run();

        Assert.That(app.Provider.GetRequiredService<Origin>().Name, Is.EqualTo("installer"));
    }

    [Test]
    public async Task Without_leaves_an_installer_out()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Without<OriginInstaller>().Run();

        Assert.That(app.Provider.GetService<Origin>(), Is.Null);
    }

    [Test]
    public async Task The_app_class_replaces_an_installer_and_the_builder_replaces_the_app_class()
    {
        await using OriginApp app = AppBuilder<OriginApp>.WithHost(new LocalHost()).Run();
        await using OriginApp built = AppBuilder<OriginApp>.WithHost(new LocalHost())
            .Configure(context => context.Single(new Origin("builder")))
            .Run();

        Assert.That(app.Origin, Is.EqualTo("app"));
        Assert.That(built.Origin, Is.EqualTo("builder"));
    }

    [Test]
    public async Task Detect_adds_the_commands_of_an_assembly_to_the_commands_of_the_app()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .Detect(typeof(PingPong.Features.Rally.Slices.Ping.Ping).Assembly)
            .Configure(context => context.UseGroupRoot("PingPong.Features"))
            .Run();

        IMessageResult library = await app.SendAsync(Operation.Of("rally/ping", ("player", "ann")));
        IMessageResult own = await app.SendAsync(new Ping("bo"));

        Assert.That(library.Error, Is.Null);
        Assert.That(own.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task An_app_with_no_default_pipeline_runs_its_operations()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .Configure(context => context.Services.WithoutDefaultPipeline().AddPipeline(new(typeof(ICommand))))
            .Run();

        IMessageResult sum = await app.SendAsync(Operation.Of("calc/add", ("a", 1), ("b", 2)));

        Assert.That(sum.Value, Is.EqualTo(3d));
    }

    [Test]
    public async Task Each_host_gives_the_child_scopes_of_the_composition([Values] bool web)
    {
        AppHost host = web ? new WebHost() : new LocalHost();
        await using ProbeApp app = AppBuilder<ProbeApp>.WithHost(host, web ? ["--urls", "http://127.0.0.1:0"] : []).Run();

        using OwnedScope child = app.Provider.GetRequiredService<Scope>().CreateChild();

        Assert.That(child.Services.GetRequiredService<Origin>(), Is.SameAs(app.Provider.GetRequiredService<Origin>()));
    }

    public sealed record Origin(string Name);

    public sealed class OriginInstaller: Installer
    {
        protected override void Install(InstallContext context)
        {
            context.Single(new Origin("installer"));
        }
    }

    public sealed class OriginApp: App
    {
        public string? Origin => Services?.GetRequiredService<Origin>().Name;

        protected override void Compose(InstallContext context)
        {
            context.Single(new Origin("app"));
        }
    }
}
