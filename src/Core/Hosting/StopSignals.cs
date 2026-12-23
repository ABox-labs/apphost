using System.Runtime.InteropServices;

namespace ABox.AppHost;

public sealed class StopSignals: IDisposable
{
    private readonly Action signal;
    private readonly PosixSignalRegistration? terminate;

    private StopSignals(Action signal)
    {
        this.signal = signal;
        Console.CancelKeyPress += OnCancel;
        try
        {
            terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                context.Cancel = true;
                signal();
            });
        }
        catch(PlatformNotSupportedException)
        {
            terminate = null;
        }
    }

    public static StopSignals Listen(Action signal)
    {
        return new(signal ?? throw new ArgumentNullException(nameof(signal)));
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancel;
        terminate?.Dispose();
    }

    private void OnCancel(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        signal();
    }
}
