namespace ABox.AppHost;

public static class AppBuilder
{
    public const string HostVariable = "APPHOST_HOST";

    private static readonly List<HostOption> hosts = [];
    private static readonly List<Action<AppComposition>> compositions = [];

    public static IReadOnlyList<HostOption> Hosts => hosts;

    internal static IReadOnlyList<Action<AppComposition>> Compositions => compositions;

    public static void Register(params HostOption[] options)
    {
        hosts.AddRange(options);
    }

    public static void AddComposition(Action<AppComposition> compose)
    {
        compositions.Add(compose);
    }

    public static AppBuilder<DefaultApp> Create(string[] args)
    {
        return AppBuilder<DefaultApp>.Create(args);
    }
}
