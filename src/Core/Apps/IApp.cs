namespace ABox.AppHost;

// The one interface for control of the app, for code inside and outside it. It is a service of the app.
public interface IApp {
    AppState State { get; }

    // The end of the run, with the exit code.
    Task<int> Completion { get; }

    Task<IMessageResult> SendAsync(object message, CancellationToken ct = default);

    // Asks for the stop and returns immediately. For code inside the app and for hosts. The first request gives the exit code.
    void RequestStop(int exitCode = 0);

    // Stops the app and waits for the end. For code outside the app.
    void Stop(int exitCode = 0);
}
