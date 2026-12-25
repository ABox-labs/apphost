using ABox.AppHost;

namespace Kiosk;

public sealed class KioskHost: Host {
    protected override void Configure(string[] args) { }

    protected override void Start(IApp app) {
        Console.WriteLine(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "kiosk.txt")).Trim());
        app.RequestStop();
    }
}
