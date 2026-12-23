namespace ABox.AppHost;

internal enum AppPhase
{
    Created,
    Composing,
    Starting,
    Running,
    StopRequested,
    Stopping,
    Stopped,
}
