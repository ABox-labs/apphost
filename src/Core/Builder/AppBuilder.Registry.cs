using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ABox.AppHost;

public static class AppBuilder
{
    public const string HostVariable = "APPHOST_HOST";

    private static readonly ConcurrentDictionary<Assembly, AppManifest> manifests = new();

    public static void Register(AppManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        manifests[manifest.App] = manifest;
    }

    public static DefaultApp Create(params string[] args)
    {
        return new AppBuilder<DefaultApp>().Create(args);
    }

    internal static IReadOnlyList<AppManifest> ManifestsOf(Type app)
    {
        List<AppManifest> found = [];
        foreach(Assembly assembly in new[] { app.Assembly, Assembly.GetEntryAssembly() }.OfType<Assembly>().Distinct())
        {
            RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
            if(manifests.TryGetValue(assembly, out AppManifest? manifest))
            {
                found.Add(manifest);
            }
        }
        return found;
    }
}
