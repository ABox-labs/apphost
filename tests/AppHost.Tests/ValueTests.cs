using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using ABox.AppHost.Hosts;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class ValueTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(10);
    private static readonly string[] jsonLikeTexts = ["[1]", """{"a":1}""", "12", "true", " x "];

    [TestCaseSource(nameof(jsonLikeTexts))]
    public async Task Each_host_keeps_a_text_that_looks_like_JSON(string text)
    {
        await using(DefaultApp app = Echo(new LocalHost()).Create())
        {
            Assert.That((await app.SendAsync(Operation.Of("x/echo", ("text", text)))).Value, Is.EqualTo(text), "local");
        }

        StringWriter console = new StringWriter();
        await Echo(new ConsoleHost(console)).Create("x", "echo", "--text", text).Completion.WaitAsync(wait);
        Assert.That(console.ToString(), Is.EqualTo(text + Environment.NewLine), "console");

        StringWriter pipe = new StringWriter();
        string line = JsonSerializer.Serialize(new { operation = "x/echo", values = new { text } });
        await Echo(new PipeHost(new StringReader(line), pipe)).Create().Completion.WaitAsync(wait);
        Assert.That(JsonDocument.Parse(pipe.ToString()).RootElement.GetProperty("value").GetString(), Is.EqualTo(text), "pipe");

        WebHost host = new WebHost();
        await using DefaultApp web = Echo(host).Create("--urls", "http://127.0.0.1:0");
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };
        HttpResponseMessage body = await http.PostAsJsonAsync("/api/x/echo", new { text });
        HttpResponseMessage query = await http.PostAsync($"/api/x/echo?text={Uri.EscapeDataString(text)}", null);
        Assert.That(await body.Content.ReadFromJsonAsync<string>(), Is.EqualTo(text), "web body");
        Assert.That(await query.Content.ReadFromJsonAsync<string>(), Is.EqualTo(text), "web query");
    }

    [TestCase("[1, 2]", 0, "3")]
    [TestCase("[1, 2", 2, "")]
    [TestCase("1", 2, "")]
    public async Task The_command_line_reads_a_list_from_JSON_text(string numbers, int code, string sum)
    {
        StringWriter output = new StringWriter();
        DefaultApp app = Echo(new ConsoleHost(output, new StringWriter())).Create("x", "sum", "--numbers", numbers);

        Assert.That(await app.Completion.WaitAsync(wait), Is.EqualTo(code));
        Assert.That(output.ToString().Trim(), Is.EqualTo(sum));
    }

    [TestCase("""{"operation":"x/echo","values":[1]}""")]
    [TestCase("""{"operation":"x/echo","values":{"text":5}}""")]
    public async Task The_pipe_gives_an_error_for_values_of_a_wrong_type(string line)
    {
        StringWriter output = new StringWriter();
        await Echo(new PipeHost(new StringReader(line), output)).Create().Completion.WaitAsync(wait);

        JsonElement error = JsonDocument.Parse(output.ToString()).RootElement.GetProperty("error");
        Assert.That(error.GetProperty("code").GetString(), Is.EqualTo(Errors.NotValid));
    }

    [Test]
    public async Task The_names_of_values_are_not_case_sensitive_and_the_last_value_wins()
    {
        StringWriter output = new StringWriter();
        string line = """{"operation":"x/echo","values":{"text":"a","TEXT":"b"}}""";
        await Echo(new PipeHost(new StringReader(line), output)).Create().Completion.WaitAsync(wait);

        Assert.That(JsonDocument.Parse(output.ToString()).RootElement.GetProperty("value").GetString(), Is.EqualTo("b"));
    }

    [TestCase("", "", "200", "\"none\"", TestName = "Web_body_none_without_a_length")]
    [TestCase("Content-Length: 0\r\n", "", "200", "\"none\"", TestName = "Web_body_none_with_a_length")]
    [TestCase("Transfer-Encoding: chunked\r\n", "0\r\n\r\n", "200", "\"none\"", TestName = "Web_body_chunked_and_empty")]
    [TestCase("Transfer-Encoding: chunked\r\n", "8\r\n{\"text\":\r\n5\r\n\"hi\"}\r\n0\r\n\r\n", "200", "\"hi\"", TestName = "Web_body_chunked_JSON")]
    [TestCase("Transfer-Encoding: chunked\r\n", "8\r\nnot json\r\n0\r\n\r\n", "400", Errors.NotValid, TestName = "Web_body_chunked_not_JSON")]
    [TestCase("Content-Length: 8\r\n", "not json", "400", Errors.NotValid, TestName = "Web_body_not_JSON")]
    [TestCase("Content-Length: 1\r\n", " ", "400", Errors.NotValid, TestName = "Web_body_only_a_space")]
    public async Task The_web_host_reads_a_body_only_if_it_is_not_empty(string header, string body, string status, string text)
    {
        WebHost host = new WebHost();
        await using DefaultApp app = new AppBuilder<DefaultApp>().UseHost(host)
            .UseRoot(Roots.Tests().Configure(services => services.AddOperation("x/default", (string text = "none") => text))).Create(["--urls", "http://127.0.0.1:0"]);
        using TcpClient client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", new Uri(host.Urls[0]).Port);
        string request = $"POST /api/x/default HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n{header}\r\n{body}";
        await client.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes(request));

        string response = await new StreamReader(client.GetStream()).ReadToEndAsync().WaitAsync(wait);

        Assert.That(response, Does.StartWith($"HTTP/1.1 {status} "));
        Assert.That(response, Does.Contain(text));
    }

    private static AppBuilder<DefaultApp> Echo(Host host)
    {
        return new AppBuilder<DefaultApp>().UseHost(host)
            .UseRoot(Roots.Tests()
                .Configure(services => services.AddOperation("x/echo", (string text) => text))
                .Configure(services => services.AddOperation("x/sum", (int[] numbers) => numbers.Sum())));
    }
}
