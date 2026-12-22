namespace ABox.AppHost;

using System.Text.Json;
using System.Text.Json.Nodes;

// The transport-neutral message of a host: a name ("group/name") and JSON values.
public sealed record Operation(string Name, JsonObject Values) {
    public static Operation Of(string name, params (string Key, object? Value)[] values) => new(name, OperationJson.Object(
        values.Select(v => KeyValuePair.Create(v.Key, JsonSerializer.SerializeToNode(v.Value, OperationJson.Options)))));
}
