namespace ABox.AppHost.Tests;

using System.Net.Http.Json;
using System.Net.Sockets;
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

    // HttpClient adds "Content-Length: 0" to a POST with no body, so the test writes the request itself.
    [TestCase("", "", "200", "\"none\"", TestName = "Web_body_none_without_a_length")]
    [TestCase("Content-Length: 0\r\n", "", "200", "\"none\"", TestName = "Web_body_none_with_a_length")]
    [TestCase("Transfer-Encoding: chunked\r\n", "0\r\n\r\n", "200", "\"none\"", TestName = "Web_body_chunked_and_empty")]
    [TestCase("Transfer-Encoding: chunked\r\n", "8\r\n{\"text\":\r\n5\r\n\"hi\"}\r\n0\r\n\r\n", "200", "\"hi\"", TestName = "Web_body_chunked_JSON")]
    [TestCase("Transfer-Encoding: chunked\r\n", "8\r\nnot json\r\n0\r\n\r\n", "400", Errors.NotValid, TestName = "Web_body_chunked_not_JSON")]
    [TestCase("Content-Length: 8\r\n", "not json", "400", Errors.NotValid, TestName = "Web_body_not_JSON")]
    [TestCase("Content-Length: 1\r\n", " ", "400", Errors.NotValid, TestName = "Web_body_only_a_space")]
    public async Task The_web_host_reads_a_body_only_if_it_is_not_empty(string header, string body, string status, string text) {
        var host = new WebHost();
        await using var app = AppBuilder<DefaultApp>.WithHost(host, ["--urls", "http://127.0.0.1:0"])
            .AddOperation("x/default", (string text = "none") => text).Run();
        using var client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", new Uri(host.Urls[0]).Port);
        var request = $"POST /api/x/default HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n{header}\r\n{body}";
        await client.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes(request));

        var response = await new StreamReader(client.GetStream()).ReadToEndAsync().WaitAsync(Wait);

        Assert.That(response, Does.StartWith($"HTTP/1.1 {status} "));
        Assert.That(response, Does.Contain(text));
    }

    static AppBuilder<DefaultApp> Echo(AppHost host, params string[] args) => AppBuilder<DefaultApp>.WithHost(host, args)
        .AddOperation("x/echo", (string text) => text)
        .AddOperation("x/sum", (int[] numbers) => numbers.Sum());
}
