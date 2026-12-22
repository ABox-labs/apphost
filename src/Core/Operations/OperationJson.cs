namespace ABox.AppHost;

using System.Text.Json;
using System.Text.Json.Nodes;

// The JSON forms that the hosts share: values in, results out, and the schema of an operation.
public static class OperationJson {
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerOptions.Web) {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // The values of a transport that reads JSON. No values give an empty object.
    public static JsonObject Values(JsonElement? values) => values switch {
        null or { ValueKind: JsonValueKind.Undefined or JsonValueKind.Null } => Object([]),
        { ValueKind: JsonValueKind.Object } body => Object(body.EnumerateObject()
            .Select(property => KeyValuePair.Create(property.Name, JsonNode.Parse(property.Value.GetRawText())))),
        _ => throw new JsonException("The values must be a JSON object."),
    };

    // An object of values. The names are not case-sensitive, and the last value of a name wins.
    internal static JsonObject Object(IEnumerable<KeyValuePair<string, JsonNode?>> values) {
        var result = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach (var (name, value) in values) {
            result[name] = value;
        }
        return result;
    }

    public static JsonNode? Value(object? value) =>
        value is null or Unit ? null : JsonSerializer.SerializeToNode(value, value.GetType(), Options);

    public static JsonObject Error(Error error) => new() { ["code"] = error.Code, ["message"] = error.Message };

    public static JsonObject Schema(OperationInfo operation) {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var parameter in operation.Parameters) {
            var schema = TypeSchema(parameter.Type);
            if (parameter.Description is { } description) {
                schema["description"] = description;
            }
            properties[parameter.Name] = schema;
            if (parameter.Required) {
                required.Add(parameter.Name);
            }
        }
        return new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
    }

    public static JsonObject Describe(OperationInfo operation) => new() {
        ["name"] = operation.Name,
        ["description"] = operation.Description,
        ["input"] = Schema(operation),
    };

    static JsonObject TypeSchema(Type type) {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (target.IsEnum) {
            return new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. Enum.GetNames(target).Select(n => (JsonNode)n)]) };
        }
        var name = Type.GetTypeCode(target) switch {
            TypeCode.Boolean => "boolean",
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
                or TypeCode.Int64 or TypeCode.UInt64 => "integer",
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal => "number",
            TypeCode.String or TypeCode.Char or TypeCode.DateTime => "string",
            _ when target == typeof(Guid) || target == typeof(DateTimeOffset) || target == typeof(TimeSpan) => "string",
            _ when target.IsArray || (target != typeof(string) && target.GetInterface("IEnumerable`1") is not null) => "array",
            _ => "object",
        };
        return new JsonObject { ["type"] = name };
    }
}
