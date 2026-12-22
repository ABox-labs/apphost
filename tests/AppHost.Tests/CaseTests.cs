namespace ABox.AppHost.Tests;

using System.Diagnostics;

// Runs each app of samples/Cases on the console host. Each app has its own manifest, so each one is a process.
[Parallelizable(ParallelScope.All)]
public class CaseTests {
    static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    [TestCase("MethodList.App", "price total --price 2.5 --count 4", 0, "10.0")]
    [TestCase("MethodList.App", "price round --price 2.5", 2, "")]
    [TestCase("Messages.App", "rally ping --player Ann", 0, "pong Ann")]
    [TestCase("Provider.App", "stock add --item apple --count 2", 0, "5")]
    [TestCase("CodeOnly", "greet hello --name Ann", 0, "Hello Ann")]
    [TestCase("CodeWithHosts", "greet bye --name Ann", 0, "Bye Ann")]
    public async Task The_case_runs(string project, string line, int code, string text) {
        // artifacts/bin/<project>/<configuration>/
        var own = new DirectoryInfo(AppContext.BaseDirectory);
        var app = Path.Combine(own.Parent!.Parent!.FullName, project, own.Name, project + ".dll");
        var start = new ProcessStartInfo("dotnet", [app, .. line.Split(' ')]) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment[AppBuilder.HostVariable] = "console";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(Wait);

        Assert.That(process.ExitCode, Is.EqualTo(code), await error);
        Assert.That(await output, text.Length == 0 ? Is.Empty : Does.Contain(text));
    }
}
