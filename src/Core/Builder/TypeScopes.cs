using System.Reflection;
using ABox.TypeScan;

namespace ABox.AppHost;

internal static class TypeScopes
{
    public static TypeScope Of(IEnumerable<Assembly> assemblies)
    {
        List<Assembly> list = [.. assemblies.Distinct()];
        return new TypeScope(list, list.SelectMany(LoadedTypes.Of).Select(t => t.Namespace).OfType<string>().Distinct(), []);
    }

    public static TypeScope Default(Type app)
    {
        return Of(new[] { app.Assembly, Assembly.GetEntryAssembly() }
            .OfType<Assembly>()
            .Where(a => a != typeof(AppHost).Assembly));
    }
}
