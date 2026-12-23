using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal sealed record OperationEntry(
    OperationInfo Info, string Target, Type Message, Func<JsonObject, Result<object>> ToMessage, Gateway? Gateway = null);

internal sealed class OperationCatalog
{
    private readonly IReadOnlyList<OperationEntry> entries;
    private readonly IReadOnlyList<string> names;

    public OperationCatalog(IEnumerable<IOperationProvider> providers, IServiceProvider services)
    {
        OperationSet set = new OperationSet(services.GetService<IServiceProviderIsService>());
        foreach(IOperationProvider provider in providers)
        {
            provider.Describe(set);
        }
        entries = [.. set.Entries.OrderBy(entry => entry.Info.Name, StringComparer.Ordinal)];
        names = [.. entries.Select(entry => entry.Info.Name)];
        Operations = [.. entries.Select(entry => entry.Info)];
    }

    public IReadOnlyList<OperationInfo> Operations { get; }

    public Result<OperationEntry> Find(string name)
    {
        Result<string> found = OperationNames.Find(names, name);
        return found.Error is { } error ? error : entries.First(entry => entry.Info.Name == found.Value);
    }

    public OperationEntry? Of(Type message)
    {
        return entries.FirstOrDefault(entry => entry.Message == message);
    }
}
