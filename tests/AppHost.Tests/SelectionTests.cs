using Calculator.Full;

namespace ABox.AppHost.Tests;

[NonParallelizable]
public class SelectionTests
{
    private static readonly HostOption consoleOption = new("Console", () => new LocalHost());
    private static readonly HostOption webOption = new("Web", () => new LocalHost());

    [Test]
    public void The_name_selects_the_host_in_any_case()
    {
        Assert.That(HostOption.Select([consoleOption, webOption], "web", out _), Is.SameAs(webOption));
    }

    [Test]
    public void One_host_needs_no_name()
    {
        Assert.That(HostOption.Select([consoleOption], null, out _), Is.SameAs(consoleOption));
    }

    [Test]
    public void Several_hosts_and_no_name_is_an_error()
    {
        Assert.That(HostOption.Select([consoleOption, webOption], "", out string? error), Is.Null);
        Assert.That(error, Does.Contain(AppBuilder.HostVariable).And.Contain("Console, Web"));
    }

    [Test]
    public void A_host_that_is_not_in_the_artifact_is_an_error()
    {
        Assert.That(HostOption.Select([consoleOption], "mcp", out string? error), Is.Null);
        Assert.That(error, Does.Contain("'mcp'").And.Contain("Console"));
    }

    [TestCase("nope", 2)]
    [TestCase("console", 0)]
    public async Task Create_selects_the_host_by_the_variable(string name, int exitCode)
    {
        Assert.That(await Selected(name), Is.EqualTo(exitCode));
    }

    [Test]
    public async Task The_build_registers_the_hosts_of_the_manifest()
    {
        TextWriter before = Console.Error;
        StringWriter error = new StringWriter();
        Console.SetError(error);
        try
        {
            await Selected("nope");
        }
        finally
        {
            Console.SetError(before);
        }

        Assert.That(error.ToString(), Does.Contain("Console").And.Contain("Pipe").And.Contain("Web").And.Contain("Mcp"));
    }

    private static async Task<int> Selected(string name)
    {
        string? before = Environment.GetEnvironmentVariable(AppBuilder.HostVariable);
        Environment.SetEnvironmentVariable(AppBuilder.HostVariable, name);
        try
        {
            return await new AppBuilder<CalculatorApp>().Create("calc", "add", "--a", "2", "--b", "3");
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppBuilder.HostVariable, before);
        }
    }
}
