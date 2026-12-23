using System.Collections.ObjectModel;

namespace ABox.AppHost;

public sealed class HostArguments(IReadOnlyDictionary<string, string?> values)
{
    public static HostArguments Empty { get; } = new(new Dictionary<string, string?>());

    public IReadOnlyDictionary<string, string?> All { get; } = new ReadOnlyDictionary<string, string?>(
        new Dictionary<string, string?>(values, StringComparer.OrdinalIgnoreCase));

    public string? this[string key] => All.TryGetValue(key, out string? value) ? value : null;

    public static HostArguments Read(IReadOnlyList<string> args)
    {
        return new(CommandLine.Parse(args).Options);
    }
}
