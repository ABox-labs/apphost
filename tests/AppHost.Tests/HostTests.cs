using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ABox.AppHost.Hosts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class HostTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(10);

    [TestCase(new[] { "calc", "add", "--a", "2", "--b", "3" }, 0, "5")]
    [TestCase(new[] { "calc", "divide", "--a", "1", "--b", "0" }, 1, "")]
    [TestCase(new[] { "nope" }, 2, "")]
    public async Task Console_runs_one_operation_and_gives_its_exit_code(string[] args, int code, string text)
    {
        StringWriter output = new StringWriter();
        StringWriter error = new StringWriter();

        int exit = await new AppBuilder<ProbeApp>().UseHost(new ConsoleHost(output, error)).Create(args).Completion.WaitAsync(wait);

        Assert.That(exit, Is.EqualTo(code));
        Assert.That(output.ToString().Trim(), Is.EqualTo(text));
        Assert.That(error.ToString(), code == 0 ? Is.Empty : Is.Not.Empty);
    }

    [TestCase("report")]
    [TestCase("report-later")]
    [TestCase("report-soon")]
    public async Task Console_exits_with_the_exit_code_property_of_the_result_and_prints_the_result(string operation)
    {
        StringWriter output = new StringWriter();

        int exit = await RunCheckAsync(operation, output);

        Assert.That(exit, Is.EqualTo(4));
        Assert.That(JsonDocument.Parse(output.ToString()).RootElement.GetProperty("finding").GetString(), Is.EqualTo("broken"));
    }

    [TestCase("number")]
    [TestCase("text-code")]
    public async Task Console_exits_with_0_for_a_result_without_an_int_exit_code_property(string operation)
    {
        StringWriter output = new StringWriter();

        int exit = await RunCheckAsync(operation, output);

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output.ToString(), Does.Contain("3"));
    }

    [Test]
    public async Task Console_exits_with_1_for_an_argument_exception_of_a_method()
    {
        int exit = await RunCheckAsync("reject", new StringWriter());

        Assert.That(exit, Is.EqualTo(1));
    }

    [Test]
    public async Task Console_help_lists_the_operations_from_the_metadata()
    {
        StringWriter output = new StringWriter();

        await new AppBuilder<ProbeApp>().UseHost(new ConsoleHost(output)).Create(["help"]).Completion.WaitAsync(wait);

        Assert.That(output.ToString(), Does.Contain("calc add --a <Double> --b <Double>"));
        Assert.That(output.ToString(), Does.Contain("Adds two numbers."));
    }

    [Test]
    public async Task Pipe_answers_each_line_and_stops_at_the_end_of_the_input()
    {
        StringReader input = new StringReader("""
            {"id":1,"operation":"calc/add","values":{"a":2,"b":3}}
            {"id":2,"operation":"calc/divide","values":{"a":1,"b":0}}
            {"id":3,"operation":"$operations"}
            not json
            """);
        StringWriter output = new StringWriter();

        int exit = await new AppBuilder<ProbeApp>().UseHost(new PipeHost(input, output)).Create().Completion.WaitAsync(wait);
        List<JsonElement> lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l).RootElement).ToList();

        Assert.That(exit, Is.EqualTo(0));
        Assert.That(lines[0].GetProperty("value").GetDouble(), Is.EqualTo(5));
        Assert.That(lines[1].GetProperty("error").GetProperty("code").GetString(), Is.EqualTo(Errors.Failed));
        Assert.That(lines[2].GetProperty("value").GetArrayLength(), Is.EqualTo(7));
        Assert.That(lines[3].GetProperty("error").GetProperty("code").GetString(), Is.EqualTo(Errors.NotValid));
    }

    [Test]
    public async Task Web_maps_each_operation_and_its_errors()
    {
        WebHost host = new WebHost();
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(host).Create(["--urls", "http://127.0.0.1:0"]);
        using HttpClient http = new HttpClient { BaseAddress = new Uri(host.Urls[0]) };

        HttpResponseMessage add = await http.PostAsJsonAsync("/api/calc/add", new { a = 2, b = 3 });
        HttpResponseMessage query = await http.PostAsync("/api/calc/subtract?a=5&b=2", null);
        HttpResponseMessage read = await http.GetAsync("/api/calc/history");
        HttpResponseMessage wrongMethod = await http.GetAsync("/api/calc/add?a=1&b=2");
        JsonElement list = await http.GetFromJsonAsync<JsonElement>("/api");
        HttpResponseMessage missing = await http.PostAsync("/api/nope", null);
        HttpResponseMessage invalid = await http.PostAsync("/api/calc/add?a=1", null);
        HttpResponseMessage failed = await http.PostAsync("/api/calc/divide?a=1&b=0", null);

        Assert.That(await add.Content.ReadAsStringAsync(), Is.EqualTo("5"));
        Assert.That(await query.Content.ReadAsStringAsync(), Is.EqualTo("3"));
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(wrongMethod.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
        Assert.That(wrongMethod.Content.Headers.Allow, Is.EqualTo(new[] { "POST" }));
        Assert.That(list.GetArrayLength(), Is.EqualTo(7));
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
    }

    [Test]
    public async Task Mcp_gives_each_operation_as_a_tool()
    {
        Pipe toServer = new Pipe();
        Pipe toClient = new Pipe();
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(new McpHost(toServer.Reader.AsStream(), toClient.Writer.AsStream())).Create();
        await using McpClient client = await McpClient.CreateAsync(new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

        IList<McpClientTool> tools = await client.ListToolsAsync();
        CallToolResult add = await client.CallToolAsync("calc_add", new Dictionary<string, object?> { ["a"] = 2, ["b"] = 3 });
        CallToolResult divide = await client.CallToolAsync("calc_divide", new Dictionary<string, object?> { ["a"] = 1, ["b"] = 0 });

        Assert.That(tools.Select(t => t.Name), Does.Contain("calc_add").And.Contain("notes_list"));
        Assert.That(tools.Single(t => t.Name == "calc_add").JsonSchema.GetProperty("required").GetArrayLength(), Is.EqualTo(2));
        Assert.That(tools.Single(t => t.Name == "notes_list").ProtocolTool.Annotations?.ReadOnlyHint, Is.True);
        Assert.That(tools.Single(t => t.Name == "calc_add").ProtocolTool.Annotations?.ReadOnlyHint, Is.False);
        Assert.That(((TextContentBlock)add.Content[0]).Text, Is.EqualTo("5"));
        Assert.That(divide.IsError, Is.True);
    }

    [Test]
    public async Task Local_needs_only_the_app()
    {
        await using ProbeApp app = new AppBuilder<ProbeApp>().UseHost(new LocalHost()).Create();

        Result<Pong> result = await app.SendAsync(new Ping("x"));

        Assert.That(result.Value.Text, Is.EqualTo("pong x"));
    }

    private static Task<int> RunCheckAsync(string operation, StringWriter output)
    {
        return new AppBuilder<DefaultApp>()
            .UseHost(new ConsoleHost(output, new StringWriter()))
            .UseRoot(Roots.Tests().Configure(services => services.Expose<Checks>("check")))
            .Create(["check", operation])
            .Completion.WaitAsync(wait);
    }

    public sealed record Report(string Finding, int ExitCode);

    public sealed record TextCode(string ExitCode);

    public sealed class Checks
    {
        public Report Report()
        {
            return new Report("broken", 4);
        }

        public async Task<Report> ReportLater()
        {
            await Task.Yield();
            return Report();
        }

        public async ValueTask<Report> ReportSoon()
        {
            await Task.Yield();
            return Report();
        }

        public int Number()
        {
            return 3;
        }

        public TextCode TextCode()
        {
            return new TextCode("3");
        }

        public Report Reject()
        {
            throw new ArgumentException("The path is not valid.");
        }
    }
}
