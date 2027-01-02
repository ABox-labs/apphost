using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class MessageTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Local_sends_the_command_and_gets_the_typed_response()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        Result<Pong> pong = await app.SendAsync(new Ping("ann"));

        Assert.That(pong.Value, Is.EqualTo(new Pong("pong ann")));
    }

    [TestCase("tests/ping")]
    [TestCase("ping")]
    public async Task The_key_and_its_short_name_find_the_command(string name)
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost()).Create();

        IMessageResult result = await app.SendAsync(Operation.Of(name, ("name", "bo")));

        Assert.That(result.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task The_message_keys_of_the_app_name_the_operations()
    {
        await using ProbeApp app = ProbeApp.On(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services => services.AddSingleton<MessageKeys, ProbeKeys>()))
            .Create();

        IMessageResult result = await app.SendAsync(Operation.Of("probe/ping", ("name", "bo")));

        Assert.That(result.Value, Is.EqualTo(new Pong("pong bo")));
    }

    [Test]
    public async Task Console_runs_the_command()
    {
        StringWriter output = new StringWriter();

        int exit = await new AppBuilder<ProbeApp>().UseHost(new ConsoleHost(output, new StringWriter()))
            .Create(["ping", "--name", "bo"]).Completion.WaitAsync(wait);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output.ToString(), Does.Contain("pong bo"));
    }

    [Test]
    public async Task Pipe_runs_the_command()
    {
        StringReader input = new StringReader("""{"id":1,"operation":"ping","values":{"name":"bo"}}""");
        StringWriter output = new StringWriter();

        await new AppBuilder<ProbeApp>().UseHost(new PipeHost(input, output)).Create().Completion.WaitAsync(wait);
        JsonElement line = JsonDocument.Parse(output.ToString()).RootElement;

        Assert.That(line.GetProperty("value").GetProperty("text").GetString(), Is.EqualTo("pong bo"));
    }

    [Test]
    public async Task Web_runs_the_command_with_the_method_of_its_effect()
    {
        WebHost host = new WebHost();
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(host).Create(["--urls", "http://127.0.0.1:0"]);
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        HttpResponseMessage pong = await http.GetAsync("/api/ping?name=bo");
        HttpResponseMessage missing = await http.GetAsync("/api/ping");

        Assert.That((await pong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString(), Is.EqualTo("pong bo"));
        Assert.That(missing.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.BadRequest), await missing.Content.ReadAsStringAsync());
    }

    public sealed class ProbeKeys: MessageKeys
    {
        protected override string KeyOf(Type message)
        {
            return $"probe/{NameOf(message)}";
        }
    }
}
