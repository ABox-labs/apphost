using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public sealed class AppManifest(Assembly app)
{
    public Assembly App { get; } = app ?? throw new ArgumentNullException(nameof(app));

    public IReadOnlyList<HostOption> Hosts { get; init; } = [];

    public IReadOnlyList<string> Projects { get; init; } = [];

    public Action<IServiceCollection> AddOperations { get; init; } = _ => { };
}
