using ABox.AppHost.Hosts;
using ABox.Composition;
using ABox.Composition.Autofac;
using ABox.Composition.Installers;
using ABox.Composition.Scopes;
using ABox.Messages;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class CompositionTests
{
    [Test]
    public async Task The_installer_of_the_app_is_detected()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        Assert.That(app.Provider.GetRequiredService<Origin>().Name, Is.EqualTo("installer"));
    }

    [Test]
    public async Task The_root_of_the_builder_replaces_the_default_root()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).UseRoot(Roots.Calculator().Without<OriginInstaller>()).Create();

        Assert.That(app.Provider.GetService<Origin>(), Is.Null);
    }

    [Test]
    public async Task Configure_of_the_root_replaces_a_service_of_an_installer()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(services => services.AddSingleton(new Origin("root"))))
            .Create();

        Assert.That(app.Provider.GetRequiredService<Origin>().Name, Is.EqualTo("root"));
    }

    [Test]
    public async Task A_root_that_detects_nothing_gets_only_the_services_of_AppHost()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(new CompositionRoot().Configure(services => services.AddOperation("app/one", () => 1)))
            .Create();

        IMessageResult one = await app.SendAsync(Operation.Of("app/one"));
        IMessageResult ping = await app.SendAsync(Operation.Of("ping", ("name", "bo")));

        Assert.That(one.Value, Is.EqualTo(1));
        Assert.That(ping.Error?.Code, Is.EqualTo(Errors.NotFound));
        Assert.That(app.Provider.GetService<Origin>(), Is.Null);
    }

    [Test]
    public async Task Two_apps_can_use_one_root()
    {
        CompositionRoot root = Roots.Calculator();
        await using ProbeApp first = ProbeApp.On(new LocalHost()).UseRoot(root).Create();
        await using ProbeApp second = ProbeApp.On(new LocalHost()).UseRoot(root).Create();

        Assert.That(first.Provider.GetServices<IApp>(), Is.EqualTo(new[] { first }));
        Assert.That(second.Provider.GetServices<IApp>(), Is.EqualTo(new[] { second }));
    }

    [Test]
    public async Task The_app_can_write_its_own_root_class()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).UseRoot(new ProbeRoot()).Create();

        Assert.That(app.Provider.GetRequiredService<Origin>().Name, Is.EqualTo("root class"));
    }

    [Test]
    public async Task An_own_root_and_an_own_container_work_together([Values] bool web)
    {
        Host host = web ? new WebHost() : new LocalHost();
        await using ProbeApp app = ProbeApp.On(host)
            .UseContainer(new AutofacBridge())
            .UseRoot(new ProbeRoot())
            .Create(web ? ["--urls", "http://127.0.0.1:0"] : []);

        Assert.That(app.Provider, Is.TypeOf<AutofacServiceProvider>());
        Assert.That(app.Provider.GetRequiredService<Origin>().Name, Is.EqualTo("root class"));
    }

    [Test]
    public async Task Detect_adds_the_commands_of_an_assembly_to_the_commands_of_the_app()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Detect(typeof(PingPong.Features.Rally.Slices.Ping.Ping).Assembly))
            .Create();

        IMessageResult library = await app.SendAsync(Operation.Of("rally/ping", ("player", "ann")));
        IMessageResult own = await app.SendAsync(new Ping("bo"));

        Assert.That(library.Error, Is.Null);
        Assert.That(own.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task An_app_with_no_default_pipeline_runs_its_operations()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Calculator().Configure(services => services.WithoutDefaultPipeline().AddPipeline(new(typeof(ICommand)))))
            .Create();

        IMessageResult sum = await app.SendAsync(Operation.Of("calc/add", ("a", 1), ("b", 2)));

        Assert.That(sum.Value, Is.EqualTo(3d));
    }

    [Test]
    public async Task Each_host_gives_the_child_scopes_of_the_composition([Values] bool web)
    {
        Host host = web ? new WebHost() : new LocalHost();
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(host).Create(web ? ["--urls", "http://127.0.0.1:0"] : []);

        using OwnedScope child = app.Provider.GetRequiredService<Scope>().CreateChild();

        Assert.That(child.Services.GetRequiredService<Origin>(), Is.SameAs(app.Provider.GetRequiredService<Origin>()));
    }

    public sealed record Origin(string Name);

    private sealed class ProbeRoot: CompositionRoot
    {
        public ProbeRoot()
        {
            Detect(typeof(ProbeRoot).Assembly);
            Configure(services => services.AddSingleton(new Origin("root class")));
        }
    }

    public sealed class OriginInstaller: Installer
    {
        protected override void Install(IServiceCollection services)
        {
            services.AddSingleton(new Origin("installer"));
        }
    }
}
