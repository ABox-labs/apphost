namespace ABox.AppHost.Hosts;

using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

// GET {prefix} lists the operations with their input schema.
// {prefix}/{group}/{name} runs one operation: the query and the JSON body give the values. The effect of the
// operation gives the HTTP method: Read is GET, Write is POST, Delete is DELETE. Another method gives 405.
// Each request runs in the request scope of ASP.NET Core.
static class OperationEndpoints {
    const string WrongMethod = "operation.wrong_method";

    public static void Map(WebApplication web, string prefix, IOperationChannel channel) {
        web.MapGet(prefix, () => Results.Json(new JsonArray([.. channel.Operations.Select(o => (JsonNode)OperationJson.Describe(o))])));
        web.MapMethods(prefix + "/{**name}", [HttpMethods.Get, HttpMethods.Post, HttpMethods.Delete],
            (HttpContext http, string name) => RunAsync(http, name, channel));
    }

    static async Task<IResult> RunAsync(HttpContext http, string name, IOperationChannel channel) {
        var found = channel.Find(name);
        if (found.Error is { } unknown) {
            return Problem(unknown);
        }
        var operation = found.Value;
        var method = MethodOf(operation.Effect);
        if (!HttpMethods.Equals(http.Request.Method, method)) {
            http.Response.Headers.Allow = method;
            return Results.Problem(title: WrongMethod, detail: $"Send '{name}' with {method}, not {http.Request.Method}.",
                statusCode: StatusCodes.Status405MethodNotAllowed);
        }
        JsonObject values;
        try {
            values = await ValuesAsync(http.Request, operation, http.RequestAborted);
        } catch (JsonException e) {
            return Problem(Errors.Of(Errors.NotValid, $"The body is not valid: {e.Message}"));
        }
        var result = await channel.SendAsync(new Operation(operation.Name, values), http.RequestAborted, http.RequestServices);
        return result.Error is { } error ? Problem(error) : Results.Json(OperationJson.Value(result.Value), OperationJson.Options);
    }

    // The query gives text values. A value of the body wins over the query. An empty body gives no values.
    static async Task<JsonObject> ValuesAsync(HttpRequest request, OperationInfo operation, CancellationToken ct) {
        var values = OperationText.Values(operation, request.Query.Select(q => KeyValuePair.Create(q.Key, (string?)q.Value.ToString())));
        if (!HttpMethods.IsPost(request.Method)) {
            return values;
        }
        // The headers do not always tell if the body is empty: a chunked body has no Content-Length.
        using var content = new MemoryStream();
        await request.Body.CopyToAsync(content, ct);
        if (content.Length == 0) {
            return values;
        }
        content.Position = 0;
        using var body = JsonDocument.Parse(content);
        foreach (var (key, value) in OperationJson.Values(body.RootElement)) {
            values[key] = value?.DeepClone();
        }
        return values;
    }

    static string MethodOf(Effect effect) => effect switch {
        Effect.Read => HttpMethods.Get,
        Effect.Delete => HttpMethods.Delete,
        _ => HttpMethods.Post,
    };

    static IResult Problem(Error error) =>
        Results.Problem(title: error.Code, detail: error.Message, statusCode: Errors.HttpStatus(error));
}
