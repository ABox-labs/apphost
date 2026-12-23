using System.Reflection;

namespace ABox.AppHost;

internal sealed class ScanList
{
    public List<Assembly> Assemblies { get; } = [];
}
