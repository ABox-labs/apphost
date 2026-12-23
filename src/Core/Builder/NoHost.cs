namespace ABox.AppHost;

internal sealed class NoHost(string error): AppHost
{
    protected override void Configure(string[] args)
    {
    }

    protected override void Start(IApp app)
    {
        Console.Error.WriteLine(error);
        app.RequestStop(2);
    }
}
