using System.Text.Json;
using System.Text.Json.Nodes;

namespace ABox.AppHost;

public static class OperationJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerOptions.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonObject Values(JsonElement? values)
    {
        return values switch
        {
            null or { ValueKind: JsonValueKind.Undefined or JsonValueKind.Null } => Object([]),
            { ValueKind: JsonValueKind.Object } body => Object(body.EnumerateObject()
                .Select(property => KeyValuePair.Create(property.Name, JsonNode.Parse(property.Value.GetRawText())))),
            _ => throw new JsonException("The values must be a JSON object."),
        };
    }

    internal static JsonObject Object(IEnumerable<KeyValuePair<string, JsonNode?>> values)
    {
        JsonObject result = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach((string? name, JsonNode? value) in values)
        {
            result[name] = value;
        }
        return result;
    }

    public static JsonNode? Value(object? value)
    {
        return value is null or Unit ? null : JsonSerializer.SerializeToNode(value, value.GetType(), Options);
    }

    public static JsonObject Error(Error error)
    {
        return new() { ["code"] = error.Code, ["message"] = error.Message };
    }

    public static JsonObject Schema(OperationInfo operation)
    {
        JsonObject properties = new JsonObject();
        JsonArray required = new JsonArray();
        foreach(OperationParameter parameter in operation.Parameters)
        {
            JsonObject schema = TypeSchema(parameter.Type);
            if(parameter.Description is { } description)
            {
                schema["description"] = description;
            }
            properties[parameter.Name] = schema;
            if(parameter.Required)
            {
                required.Add(parameter.Name);
            }
        }
        return new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
    }

    public static JsonObject Describe(OperationInfo operation)
    {
        return new()
        {
            ["name"] = operation.Name,
            ["description"] = operation.Description,
            ["input"] = Schema(operation),
        };
    }

    private static JsonObject TypeSchema(Type type)
    {
        Type target = Nullable.GetUnderlyingType(type) ?? type;
        if(target.IsEnum)
        {
            return new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. Enum.GetNames(target).Select(n => (JsonNode)n)]) };
        }
        string name = Type.GetTypeCode(target) switch
        {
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
