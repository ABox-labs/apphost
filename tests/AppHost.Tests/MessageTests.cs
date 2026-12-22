namespace ABox.AppHost.Tests;

using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;

// The message integration: one command type (Ping) reaches each host and the local send, with no other definition.
[NonParallelizable]
public class MessageTests {
    static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Local_sends_the_command_and_gets_the_typed_response() {
        await using var app = ProbeApp.On(new LocalHost()).Run();

        Result<Pong> pong = await app.SendAsync(new Ping("ann"));

        Assert.That(pong.Value, Is.EqualTo(new Pong("pong ann")));
    }

    [TestCase(null, "ping")]
    [TestCase("ABox.AppHost", "tests/ping")]
    [TestCase("ABox.AppHost", "ping")]
    [TestCase("ABox.AppHost.Tests", "ping")]
    [TestCase("ABox.App", "ping")]
    public async Task The_group_is_the_first_part_below_the_group_root(string? root, string key) {
        var builder = ProbeApp.On(new LocalHost());
        await using var app = (root is null ? builder : builder.UseGroupRoot(root)).Run();

        var result = await app.SendAsync(Operation.Of(key, ("name", "bo")));

        Assert.That(result.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task Console_runs_the_command() {
        var output = new StringWriter();

        var exit = await AppBuilder<ProbeApp>.WithHost(new ConsoleHost(output, new StringWriter()), ["ping", "--name", "bo"])
            .Run().Completion.WaitAsync(Wait);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output.ToString(), Does.Contain("pong bo"));
    }

    [Test]
    public async Task Pipe_runs_the_command() {
        var input = new StringReader("""{"id":1,"operation":"ping","values":{"name":"bo"}}""");
        var output = new StringWriter();

        await AppBuilder<ProbeApp>.WithHost(new PipeHost(input, output)).Run().Completion.WaitAsync(Wait);
        var line = JsonDocument.Parse(output.ToString()).RootElement;

        Assert.That(line.GetProperty("value").GetProperty("text").GetString(), Is.EqualTo("pong bo"));
    }

    [Test]
    public async Task Web_runs_the_command_with_the_method_of_its_effect() {
        var host = new WebHost();
        await using var app = AppBuilder<ProbeApp>.WithHost(host, ["--urls", "http://127.0.0.1:0"]).Run();
        using var http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        var pong = await http.GetAsync("/api/ping?name=bo");
        var missing = await http.GetAsync("/api/ping");

        Assert.That((await pong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString(), Is.EqualTo("pong bo"));
        Assert.That(missing.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.BadRequest), await missing.Content.ReadAsStringAsync());
    }
}
