namespace ABox.AppHost;

internal sealed class RoutingChannel(AppHost host): IOperationChannel
{
    public IReadOnlyList<OperationInfo> Operations => host.Catalog?.Operations ?? [];

    public Result<OperationInfo> Find(string name)
    {
        IReadOnlyList<OperationInfo> operations = Operations;
        Result<string> found = OperationNames.Find([.. operations.Select(o => o.Name)], name);
        return found.Error is { } error ? error : operations.First(o => o.Name == found.Value);
    }

    public Task<IMessageResult> SendAsync(object message, CancellationToken ct = default, IServiceProvider? scope = null)
    {
        return host.RouteAsync(message, ct, scope);
    }
}
