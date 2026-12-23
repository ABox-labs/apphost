using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace ABox.AppHost.Hosts;

internal static class McpTools
{
    public static McpServerOptions Options(string name, IOperationChannel channel)
    {
        return new()
        {
            ServerInfo = new Implementation { Name = name, Version = "0.1.0" },
            Handlers = new McpServerHandlers
            {
                ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = [.. channel.Operations.Select(ToolOf)] }),
                CallToolHandler = (request, ct) => CallAsync(request.Params, channel, ct),
            },
        };
    }

    private static Tool ToolOf(OperationInfo operation)
    {
        return new()
        {
            Name = OperationNames.Tool(operation.Name),
            Description = operation.Description,
            InputSchema = JsonSerializer.SerializeToElement(OperationJson.Schema(operation)),
            Annotations = new ToolAnnotations
            {
                ReadOnlyHint = operation.Effect == Effect.Read,
                DestructiveHint = operation.Effect == Effect.Delete,
            },
        };
    }

    private static async ValueTask<CallToolResult> CallAsync(CallToolRequestParams? request, IOperationChannel channel, CancellationToken ct)
    {
        string tool = request?.Name ?? "";
        string name = channel.Operations.FirstOrDefault(o => OperationNames.Tool(o.Name) == tool)?.Name ?? tool;
        JsonElement? arguments = request?.Arguments is { } given ? JsonSerializer.SerializeToElement(given) : (JsonElement?)null;
        IMessageResult result = await channel.SendAsync(new Operation(name, OperationJson.Values(arguments)), ct).ConfigureAwait(false);
        if(result.Error is { } error)
        {
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = $"{error.Code}: {error.Message}" }] };
        }
        JsonNode? value = OperationJson.Value(result.Value);
        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = value?.ToJsonString(OperationJson.Options) ?? "" }],
            StructuredContent = value is JsonObject ? JsonSerializer.SerializeToElement(value) : null,
        };
    }
}
