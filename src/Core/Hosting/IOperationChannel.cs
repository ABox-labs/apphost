namespace ABox.AppHost;

public interface IOperationChannel
{
    IReadOnlyList<OperationInfo> Operations { get; }

    Result<OperationInfo> Find(string name);

    Task<IMessageResult> SendAsync(object message, CancellationToken ct = default, IServiceProvider? scope = null);
}
