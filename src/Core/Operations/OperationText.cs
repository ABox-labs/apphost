using System.Text.Json;
using System.Text.Json.Nodes;

namespace ABox.AppHost;

public static class OperationText
{
    public static JsonObject Values(OperationInfo operation, IEnumerable<KeyValuePair<string, string?>> texts)
    {
        return OperationJson.Object(texts.Select(pair => KeyValuePair.Create(pair.Key, Value(operation, pair.Key, pair.Value))));
    }

    private static JsonNode? Value(OperationInfo operation, string name, string? text)
    {
        if(text is null)
        {
            return null;
        }
        OperationParameter? parameter = operation.Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if(parameter is not null && parameter.Type != typeof(string) && text.TrimStart() is ['{' or '[', ..])
        {
            try
            {
                return JsonNode.Parse(text);
            }
            catch(JsonException)
            {
            }
        }
        return JsonValue.Create(text);
    }
}
