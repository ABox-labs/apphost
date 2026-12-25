using First;
using Second;

namespace ABox.AppHost.Tests;

public class ManifestTests
{
    [Test]
    public async Task Two_apps_in_one_process_get_only_their_own_operations()
    {
        await using FirstApp first = new AppBuilder<FirstApp>().UseHost(new LocalHost()).Create();
        await using SecondApp second = new AppBuilder<SecondApp>().UseHost(new LocalHost()).Create();

        Assert.That((await Hello(first, "first")).Value, Is.EqualTo("First says hello to bo"));
        Assert.That((await Hello(first, "second")).Error?.Code, Is.EqualTo(Errors.NotFound));
        Assert.That((await Hello(second, "second")).Value, Is.EqualTo("Second says hello to bo"));
        Assert.That((await Hello(second, "first")).Error?.Code, Is.EqualTo(Errors.NotFound));
    }

    [Test]
    public async Task UseHost_and_UseRoot_keep_the_operations_of_the_manifest()
    {
        await using FirstApp app = new AppBuilder<FirstApp>()
            .UseHost(new LocalHost())
            .UseRoot(new Composition.CompositionRoot())
            .Create();

        Assert.That((await Hello(app, "first")).Value, Is.EqualTo("First says hello to bo"));
    }

    [Test]
    public async Task An_app_of_another_assembly_gets_no_operations_of_a_manifest()
    {
        await using FirstApp first = new AppBuilder<FirstApp>().UseHost(new LocalHost()).Create();
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        Assert.That((await Hello(app, "first")).Error?.Code, Is.EqualTo(Errors.NotFound));
    }

    private static Task<IMessageResult> Hello(App app, string group)
    {
        return app.SendAsync(Operation.Of($"{group}/hello", ("name", "bo")));
    }
}
