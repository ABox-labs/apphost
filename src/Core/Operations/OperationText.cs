namespace ABox.AppHost;

using System.Text.Json;
using System.Text.Json.Nodes;

// Text values (a command line, a URL query) as JSON values. The type of the parameter tells how to read a text:
// a list or an object from JSON text, each other value as text. The binder reads numbers and true/false from text.
public static class OperationText {
    public static JsonObject Values(OperationInfo operation, IEnumerable<KeyValuePair<string, string?>> texts) =>
        OperationJson.Object(texts.Select(pair => KeyValuePair.Create(pair.Key, Value(operation, pair.Key, pair.Value))));

    static JsonNode? Value(OperationInfo operation, string name, string? text) {
        if (text is null) {
            return null;
        }
        var parameter = operation.Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (parameter is not null && parameter.Type != typeof(string) && text.TrimStart() is ['{' or '[', ..]) {
            try {
                return JsonNode.Parse(text);
            } catch (JsonException) {
                // The binder gives the error, with the name of the value.
            }
        }
        return JsonValue.Create(text);
    }
}
