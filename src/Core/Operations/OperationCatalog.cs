namespace ABox.AppHost;

using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

// One operation: what a host shows, the message type, and how the values become the message.
// Gateway is the owner of a command that runs in another container.
sealed record OperationEntry(
    OperationInfo Info, string Target, Type Message, Func<JsonObject, Result<object>> ToMessage, Gateway? Gateway = null);

// The operations of all providers. The routing finds each send in it, and the hosts show it.
sealed class OperationCatalog {
    readonly IReadOnlyList<OperationEntry> entries;
    readonly IReadOnlyList<string> names;

    public OperationCatalog(IEnumerable<IOperationProvider> providers, IServiceProvider services) {
        var set = new OperationSet(services.GetService<IServiceProviderIsService>());
        foreach (var provider in providers) {
            provider.Describe(set);
        }
        entries = [.. set.Entries.OrderBy(entry => entry.Info.Name, StringComparer.Ordinal)];
        names = [.. entries.Select(entry => entry.Info.Name)];
        Operations = [.. entries.Select(entry => entry.Info)];
    }

    public IReadOnlyList<OperationInfo> Operations { get; }

    // The full name, or a short name that one operation has.
    public Result<OperationEntry> Find(string name) {
        var found = OperationNames.Find(names, name);
        return found.Error is { } error ? error : entries.First(entry => entry.Info.Name == found.Value);
    }

    public OperationEntry? Of(Type message) => entries.FirstOrDefault(entry => entry.Message == message);
}
