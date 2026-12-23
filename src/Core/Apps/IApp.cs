namespace ABox.AppHost;

public interface IApp
{
    AppState State { get; }

    Task<int> Completion { get; }

    Task<IMessageResult> SendAsync(object message, CancellationToken ct = default);

    void RequestStop(int exitCode = 0);

    void Stop(int exitCode = 0);
}
