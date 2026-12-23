using System.Text.Json;
using System.Text.Json.Nodes;

namespace ABox.AppHost.Hosts;

internal static class PipeProtocol
{
    public const string ListOperation = "$operations";

    public static async Task<string> AnswerAsync(string line, IOperationChannel channel, CancellationToken ct)
    {
        JsonElement? id = null;
        JsonObject answer;
        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;
            id = root.TryGetProperty("id", out JsonElement given) ? given.Clone() : null;
            string name = root.TryGetProperty("operation", out JsonElement operation) ? operation.GetString() ?? "" : "";
            if(name == ListOperation)
            {
                answer = Ok(id, new JsonArray([.. channel.Operations.Select(o => (JsonNode)OperationJson.Describe(o))]));
            }
            else
            {
                JsonObject values = OperationJson.Values(root.TryGetProperty("values", out JsonElement found) ? found : null);
                IMessageResult result = await channel.SendAsync(new Operation(name, values), ct).ConfigureAwait(false);
                answer = result.Error is { } error ? Failed(id, error) : Ok(id, OperationJson.Value(result.Value));
            }
        }
        catch(JsonException e)
        {
            answer = Failed(id, Errors.Of(Errors.NotValid, $"The line is not valid: {e.Message}"));
        }
        return answer.ToJsonString(OperationJson.Options);
    }

    private static JsonObject Ok(JsonElement? id, JsonNode? value)
    {
        return new() { ["id"] = Id(id), ["ok"] = true, ["value"] = value };
    }

    private static JsonObject Failed(JsonElement? id, Error error)
    {
        return new() { ["id"] = Id(id), ["ok"] = false, ["error"] = OperationJson.Error(error) };
    }

    private static JsonNode? Id(JsonElement? id)
    {
        return id is { } value ? JsonNode.Parse(value.GetRawText()) : null;
    }
}
