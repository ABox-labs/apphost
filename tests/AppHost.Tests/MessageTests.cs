using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class MessageTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Local_sends_the_command_and_gets_the_typed_response()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Run();

        Result<Pong> pong = await app.SendAsync(new Ping("ann"));

        Assert.That(pong.Value, Is.EqualTo(new Pong("pong ann")));
    }

    [TestCase(null, "ping")]
    [TestCase("ABox.AppHost", "tests/ping")]
    [TestCase("ABox.AppHost", "ping")]
    [TestCase("ABox.AppHost.Tests", "ping")]
    [TestCase("ABox.App", "ping")]
    public async Task The_group_is_the_first_part_below_the_group_root(string? root, string key)
    {
        AppBuilder<ProbeApp> builder = ProbeApp.On(new LocalHost());
        await using ProbeApp app = (root is null ? builder : builder.Configure(context => context.UseGroupRoot(root))).Run();

        IMessageResult result = await app.SendAsync(Operation.Of(key, ("name", "bo")));

        Assert.That(result.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task Console_runs_the_command()
    {
        StringWriter output = new StringWriter();

        int exit = await AppBuilder<ProbeApp>.WithHost(new ConsoleHost(output, new StringWriter()), ["ping", "--name", "bo"])
            .Run().Completion.WaitAsync(wait);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output.ToString(), Does.Contain("pong bo"));
    }

    [Test]
    public async Task Pipe_runs_the_command()
    {
        StringReader input = new StringReader("""{"id":1,"operation":"ping","values":{"name":"bo"}}""");
        StringWriter output = new StringWriter();

        await AppBuilder<ProbeApp>.WithHost(new PipeHost(input, output)).Run().Completion.WaitAsync(wait);
        JsonElement line = JsonDocument.Parse(output.ToString()).RootElement;

        Assert.That(line.GetProperty("value").GetProperty("text").GetString(), Is.EqualTo("pong bo"));
    }

    [Test]
    public async Task Web_runs_the_command_with_the_method_of_its_effect()
    {
        WebHost host = new WebHost();
        await using ProbeApp app = AppBuilder<ProbeApp>.WithHost(host, ["--urls", "http://127.0.0.1:0"]).Run();
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        HttpResponseMessage pong = await http.GetAsync("/api/ping?name=bo");
        HttpResponseMessage missing = await http.GetAsync("/api/ping");

        Assert.That((await pong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString(), Is.EqualTo("pong bo"));
        Assert.That(missing.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.BadRequest), await missing.Content.ReadAsStringAsync());
    }
}
