namespace ABox.AppHost.Tests;

using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;

// The values of an operation are JSON. Only the command line and the URL query give text, and the type of the
// parameter tells how to read it.
[NonParallelizable]
public class ValueTests {
    static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    static readonly string[] JsonLikeTexts = ["[1]", """{"a":1}""", "12", "true", " x "];

    [TestCaseSource(nameof(JsonLikeTexts))]
    public async Task Each_host_keeps_a_text_that_looks_like_JSON(string text) {
        await using (var app = Echo(new LocalHost()).Run()) {
            Assert.That((await app.SendAsync(Operation.Of("x/echo", ("text", text)))).Value, Is.EqualTo(text), "local");
        }

        var console = new StringWriter();
        await Echo(new ConsoleHost(console), "x", "echo", "--text", text).Run().Completion.WaitAsync(Wait);
        Assert.That(console.ToString(), Is.EqualTo(text + Environment.NewLine), "console");

        var pipe = new StringWriter();
        var line = JsonSerializer.Serialize(new { operation = "x/echo", values = new { text } });
        await Echo(new PipeHost(new StringReader(line), pipe)).Run().Completion.WaitAsync(Wait);
        Assert.That(JsonDocument.Parse(pipe.ToString()).RootElement.GetProperty("value").GetString(), Is.EqualTo(text), "pipe");

        var host = new WebHost();
        await using var web = Echo(host, "--urls", "http://127.0.0.1:0").Run();
        using var http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };
        var body = await http.PostAsJsonAsync("/api/x/echo", new { text });
        var query = await http.PostAsync($"/api/x/echo?text={Uri.EscapeDataString(text)}", null);
        Assert.That(await body.Content.ReadFromJsonAsync<string>(), Is.EqualTo(text), "web body");
        Assert.That(await query.Content.ReadFromJsonAsync<string>(), Is.EqualTo(text), "web query");
    }

    [TestCase("[1, 2]", 0, "3")]
    [TestCase("[1, 2", 2, "")]
    [TestCase("1", 2, "")]
    public async Task The_command_line_reads_a_list_from_JSON_text(string numbers, int code, string sum) {
        var output = new StringWriter();
        var app = Echo(new ConsoleHost(output, new StringWriter()), "x", "sum", "--numbers", numbers).Run();

        Assert.That(await app.Completion.WaitAsync(Wait), Is.EqualTo(code));
        Assert.That(output.ToString().Trim(), Is.EqualTo(sum));
    }

    [TestCase("""{"operation":"x/echo","values":[1]}""")]
    [TestCase("""{"operation":"x/echo","values":{"text":5}}""")]
    public async Task The_pipe_gives_an_error_for_values_of_a_wrong_type(string line) {
        var output = new StringWriter();
        await Echo(new PipeHost(new StringReader(line), output)).Run().Completion.WaitAsync(Wait);

        var error = JsonDocument.Parse(output.ToString()).RootElement.GetProperty("error");
        Assert.That(error.GetProperty("code").GetString(), Is.EqualTo(Errors.NotValid));
    }

    [Test]
    public async Task The_names_of_values_are_not_case_sensitive_and_the_last_value_wins() {
        var output = new StringWriter();
        var line = """{"operation":"x/echo","values":{"text":"a","TEXT":"b"}}""";
        await Echo(new PipeHost(new StringReader(line), output)).Run().Completion.WaitAsync(Wait);

        Assert.That(JsonDocument.Parse(output.ToString()).RootElement.GetProperty("value").GetString(), Is.EqualTo("b"));
    }

    static AppBuilder<DefaultApp> Echo(AppHost host, params string[] args) => AppBuilder<DefaultApp>.WithHost(host, args)
        .AddOperation("x/echo", (string text) => text)
        .AddOperation("x/sum", (int[] numbers) => numbers.Sum());
}
