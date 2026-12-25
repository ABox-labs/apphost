using System.Reflection;
using ABox.Composition.Installers;

namespace ABox.AppHost;

public sealed class AppManifest(Assembly app)
{
    public Assembly App { get; } = app ?? throw new ArgumentNullException(nameof(app));

    public IReadOnlyList<HostOption> Hosts { get; init; } = [];

    public IReadOnlyList<string> Projects { get; init; } = [];

    public Action<InstallContext> AddOperations { get; init; } = _ => { };
}
