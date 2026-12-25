namespace ABox.AppHost.Tests;

public class MetadataTests
{
    [Test]
    public async Task The_catalog_has_the_values_but_not_the_services()
    {
        ExposeTests.ListHost host = new ExposeTests.ListHost();
        await using ProbeApp app = ProbeApp.On(host).Create();
        IReadOnlyList<OperationInfo> operations = host.Operations;

        OperationInfo add = operations.Single(o => o.Name == "calc/add");
        OperationInfo notes = operations.Single(o => o.Name == "notes/add");

        Assert.That(add.Description, Is.EqualTo("Adds two numbers."));
        Assert.That(add.Parameters.Select(p => (p.Name, p.Required)), Is.EqualTo(new[] { ("a", true), ("b", true) }));
        Assert.That(add.Parameters[0].Description, Is.EqualTo("The first number."));
        Assert.That(notes.Parameters.Select(p => (p.Name, p.Required)), Is.EqualTo(new[] { ("text", true), ("tags", false) }));
        Assert.That(operations.Single(o => o.Name == "notes/list").Parameters, Is.Empty);
    }

    [Test]
    public async Task A_command_gives_its_key_values_description_and_result()
    {
        ExposeTests.ListHost host = new ExposeTests.ListHost();
        await using ProbeApp app = ProbeApp.On(host).Create();
        IReadOnlyList<OperationInfo> operations = host.Operations;

        OperationInfo ping = operations.Single(o => o.Name == "tests/ping");

        Assert.That(ping.Description, Is.EqualTo("Answers with pong and the name."));
        Assert.That(ping.Parameters.Select(p => (p.Name, p.Required)), Is.EqualTo(new[] { ("Name", true) }));
        Assert.That(ping.Result, Is.EqualTo(typeof(Pong)));
    }

    [Test]
    public void The_schema_gives_JSON_types()
    {
        OperationInfo operation = new OperationInfo("x/y", null,
            [new("n", typeof(int), true), new("d", typeof(double), false), new("s", typeof(string[]), false), new("e", typeof(DayOfWeek), false)],
            typeof(Unit));

        string schema = OperationJson.Schema(operation).ToJsonString();

        Assert.That(schema, Does.Contain("\"n\":{\"type\":\"integer\"}"));
        Assert.That(schema, Does.Contain("\"d\":{\"type\":\"number\"}"));
        Assert.That(schema, Does.Contain("\"s\":{\"type\":\"array\"}"));
        Assert.That(schema, Does.Contain("\"Monday\""));
        Assert.That(schema, Does.Contain("\"required\":[\"n\"]"));
    }

    [TestCase("calc/add", "calc add", "calc_add")]
    public void One_name_has_a_form_for_each_transport(string name, string cli, string tool)
    {
        Assert.That(OperationNames.Cli(name), Is.EqualTo(cli));
        Assert.That(OperationNames.Tool(name), Is.EqualTo(tool));
        Assert.That(OperationNames.Of("Notes", "AddTag"), Is.EqualTo("notes/add-tag"));
        Assert.That(OperationNames.Of("HTTPClient", "GetAll"), Is.EqualTo("http-client/get-all"));
        Assert.That(OperationNames.Of(null, "GetAll"), Is.EqualTo("get-all"));
    }

    [Test]
    public void The_command_line_parser_reads_words_and_options()
    {
        CommandLine line = CommandLine.Parse(["calc", "add", "--a", "2", "--b=3", "--c", "-1", "--verbose", "-batchmode"]);

        Assert.That(line.Words, Is.EqualTo(new[] { "calc", "add" }));
        Assert.That(line.Options["a"], Is.EqualTo("2"));
        Assert.That(line.Options["b"], Is.EqualTo("3"));
        Assert.That(line.Options["c"], Is.EqualTo("-1"));
        Assert.That(line.Options["verbose"], Is.EqualTo("true"));
        Assert.That(line.Options.ContainsKey("batchmode"), Is.False);
    }
}
