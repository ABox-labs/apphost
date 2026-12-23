using Calculator.Full;

namespace ABox.AppHost.Tests;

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

    [Test]
    public async Task A_failed_selection_exits_with_2()
    {
        Assert.That(await AppBuilder<CalculatorApp>.Create([], "mcp", [consoleOption]).Run(), Is.EqualTo(2));
    }

    [Test]
    public async Task The_selected_host_runs_the_app()
    {
        HostOption console = new HostOption("Console", () => new Hosts.ConsoleHost());
        string[] args = ["calc", "add", "--a", "2", "--b", "3"];
        Assert.That(await AppBuilder<CalculatorApp>.Create(args, "console", [console]).Run(), Is.EqualTo(0));
    }

    [Test]
    public void The_build_registers_the_hosts_of_the_manifest()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof(CalculatorApp).Module.ModuleHandle);
        Assert.That(AppBuilder.Hosts.Select(host => host.Name), Is.EquivalentTo(new[] { "Console", "Pipe", "Web", "Mcp" }));
    }
}
