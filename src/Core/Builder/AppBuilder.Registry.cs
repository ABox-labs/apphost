using ABox.Composition.Installers;

namespace ABox.AppHost;

public static class AppBuilder
{
    public const string HostVariable = "APPHOST_HOST";

    public static IReadOnlyList<HostOption> Hosts => Registration.Hosts;

    internal static HostRegistration Registration { get; } = new();

    public static void Register(params HostOption[] options)
    {
        Registration.Hosts.AddRange(options);
    }

    public static void AddProject(string assemblyName)
    {
        Registration.Projects.Add(assemblyName);
    }

    public static void AddOperations(Action<InstallContext> add)
    {
        Registration.Operations.Add(add);
    }

    public static AppBuilder<DefaultApp> Create(string[] args)
    {
        return AppBuilder<DefaultApp>.Create(args);
    }
}
