namespace ABox.AppHost;

// The host of a failed selection: it writes the error and stops the app with exit code 2.
sealed class NoHost(string error) : AppHost {
    protected override void Configure(string[] args) {
    }

    protected override void Start(IApp app) {
        Console.Error.WriteLine(error);
        app.RequestStop(2);
    }
}
