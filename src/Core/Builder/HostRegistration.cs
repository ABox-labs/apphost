using ABox.Composition.Installers;

namespace ABox.AppHost;

internal sealed class HostRegistration
{
    public List<HostOption> Hosts { get; } = [];

    public List<string> Projects { get; } = [];

    public List<Action<InstallContext>> Operations { get; } = [];
}
