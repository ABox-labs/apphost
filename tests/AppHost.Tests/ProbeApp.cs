using Calculator.Full;

namespace ABox.AppHost.Tests;

public sealed class ProbeApp: CalculatorApp
{
    public IServiceProvider Provider => Services ?? throw new InvalidOperationException("The app does not run.");

    public static AppBuilder<ProbeApp> On(Host host)
    {
        return new AppBuilder<ProbeApp>().UseHost(host);
    }
}
