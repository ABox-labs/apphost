namespace ABox.AppHost.Tests;

public class ProviderTests
{
    [Test]
    public void Two_operations_with_one_name_stop_the_start()
    {
        InvalidOperationException? error = Assert.Throws<InvalidOperationException>(() => App()
            .UseRoot(Roots.Tests().Configure(services => services.AddOperation("ping", () => 1)).Configure(services => services.AddOperation("Ping", () => 2))).Create());

        Assert.That(error!.Message, Does.Contain("Two operations have the name 'Ping'"));
    }

    [Test]
    public async Task Named_methods_are_the_only_operations_of_a_type()
    {
        await using DefaultApp app = App().UseRoot(Roots.Tests().Configure(services => services.Expose<Tools>("tools", nameof(Tools.One)))).Create();

        Assert.That((await app.SendAsync(Operation.Of("tools/one"))).Value, Is.EqualTo(1));
        Assert.That((await app.SendAsync(Operation.Of("tools/two"))).Error?.Code, Is.EqualTo(Errors.NotFound));
    }

    [Test]
    public async Task An_exposed_type_with_no_group_gives_names_with_no_group()
    {
        await using DefaultApp app = App().UseRoot(Roots.Tests().Configure(services => services.Expose<Tools>()).Configure(services => services.WithoutMessageIntegration())).Create();

        Assert.That((await app.SendAsync(Operation.Of("nope"))).Error?.Message, Does.Contain("The operations are: one, two."));
    }

    [TestCase("Missing")]
    [TestCase("Twice")]
    public void A_method_that_is_not_one_method_stops_the_start(string method)
    {
        Assert.Throws<InvalidOperationException>(() => App().UseRoot(Roots.Tests().Configure(services => services.Expose<Overloads>("tools", method))).Create());
    }

    [Test]
    public async Task A_provider_method_uses_only_NET_types()
    {
        await using DefaultApp app = App()
            .UseRoot(Roots.Tests().Configure(services => services.AddProvider(() => new Dictionary<string, Delegate> { ["own/say"] = (string text) => "said " + text })))
            .Create();

        Assert.That((await app.SendAsync(Operation.Of("own/say", ("text", "hi")))).Value, Is.EqualTo("said hi"));
        Assert.That((await app.SendAsync(Operation.Of("own/say"))).Error?.Code, Is.EqualTo(Errors.NotValid));
    }

    private static AppBuilder<DefaultApp> App()
    {
        return new AppBuilder<DefaultApp>().UseHost(new LocalHost());
    }

    public sealed class Tools
    {
        public int One()
        {
            return 1;
        }

        public int Two()
        {
            return 2;
        }
    }

    public sealed class Overloads
    {
        public int Twice()
        {
            return 3;
        }

        public int Twice(int count)
        {
            return count;
        }
    }
}
