using System.Text.Json;
using System.Text.Json.Nodes;

namespace ABox.AppHost;

public sealed record Operation(string Name, JsonObject Values)
{
    public static Operation Of(string name, params (string Key, object? Value)[] values)
    {
        return new(name, OperationJson.Object(
            values.Select(v => KeyValuePair.Create(v.Key, JsonSerializer.SerializeToNode(v.Value, OperationJson.Options)))));
    }
}
