using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace ABox.AppHost.Hosts;

internal static class OperationEndpoints
{
    private const string WrongMethod = "operation.wrong_method";

    public static void Map(WebApplication web, string prefix, IOperationChannel channel)
    {
        web.MapGet(prefix, () => Results.Json(new JsonArray([.. channel.Operations.Select(o => (JsonNode)OperationJson.Describe(o))])));
        web.MapMethods(prefix + "/{**name}", [HttpMethods.Get, HttpMethods.Post, HttpMethods.Delete],
            (HttpContext http, string name) => RunAsync(http, name, channel));
    }

    private static async Task<IResult> RunAsync(HttpContext http, string name, IOperationChannel channel)
    {
        Result<OperationInfo> found = channel.Find(name);
        if(found.Error is { } unknown)
        {
            return Problem(unknown);
        }
        OperationInfo operation = found.Value;
        string method = MethodOf(operation.Effect);
        if(!HttpMethods.Equals(http.Request.Method, method))
        {
            http.Response.Headers.Allow = method;
            return Results.Problem(title: WrongMethod, detail: $"Send '{name}' with {method}, not {http.Request.Method}.",
                statusCode: StatusCodes.Status405MethodNotAllowed);
        }
        JsonObject values;
        try
        {
            values = await ValuesAsync(http.Request, operation, http.RequestAborted);
        }
        catch(JsonException e)
        {
            return Problem(Errors.Of(Errors.NotValid, $"The body is not valid: {e.Message}"));
        }
        IMessageResult result = await channel.SendAsync(new Operation(operation.Name, values), http.RequestAborted, http.RequestServices);
        return result.Error is { } error ? Problem(error) : Results.Json(OperationJson.Value(result.Value), OperationJson.Options);
    }

    private static async Task<JsonObject> ValuesAsync(HttpRequest request, OperationInfo operation, CancellationToken ct)
    {
        JsonObject values = OperationText.Values(operation, request.Query.Select(q => KeyValuePair.Create(q.Key, (string?)q.Value.ToString())));
        if(!HttpMethods.IsPost(request.Method))
        {
            return values;
        }
        using MemoryStream content = new MemoryStream();
        await request.Body.CopyToAsync(content, ct);
        if(content.Length == 0)
        {
            return values;
        }
        content.Position = 0;
        using JsonDocument body = JsonDocument.Parse(content);
        foreach((string? key, JsonNode? value) in OperationJson.Values(body.RootElement))
        {
            values[key] = value?.DeepClone();
        }
        return values;
    }

    private static string MethodOf(Effect effect)
    {
        return effect switch
        {
            Effect.Read => HttpMethods.Get,
            Effect.Delete => HttpMethods.Delete,
            _ => HttpMethods.Post,
        };
    }

    private static IResult Problem(Error error)
    {
        return Results.Problem(title: error.Code, detail: error.Message, statusCode: Errors.HttpStatus(error));
    }
}
