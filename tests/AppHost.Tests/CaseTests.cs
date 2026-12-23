using System.Diagnostics;

namespace ABox.AppHost.Tests;

[Parallelizable(ParallelScope.All)]
public class CaseTests
{
    private static readonly TimeSpan wait = TimeSpan.FromSeconds(30);

    [TestCase("MethodList.App", "price total --price 2.5 --count 4", 0, "10.0")]
    [TestCase("MethodList.App", "price round --price 2.5", 2, "")]
    [TestCase("Messages.App", "rally ping --player Ann", 0, "pong Ann")]
    [TestCase("Provider.App", "stock add --item apple --count 2", 0, "5")]
    [TestCase("CodeOnly", "greet hello --name Ann", 0, "Hello Ann")]
    [TestCase("CodeWithHosts", "greet bye --name Ann", 0, "Bye Ann")]
    public async Task The_case_runs(string project, string line, int code, string text)
    {
        DirectoryInfo own = new DirectoryInfo(AppContext.BaseDirectory);
        string app = Path.Combine(own.Parent!.Parent!.FullName, project, own.Name, project + ".dll");
        ProcessStartInfo start = new ProcessStartInfo("dotnet", [app, .. line.Split(' ')]) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment[AppBuilder.HostVariable] = "console";

        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(wait);

        Assert.That(process.ExitCode, Is.EqualTo(code), await error);
        Assert.That(await output, text.Length == 0 ? Is.Empty : Does.Contain(text));
    }
}
