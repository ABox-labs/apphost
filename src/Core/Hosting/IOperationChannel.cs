namespace ABox.AppHost;

// The view of the host routing that a transport uses: the operations, and the send.
// A transport never calls a provider or the bus.
public interface IOperationChannel {
    IReadOnlyList<OperationInfo> Operations { get; }

    // Finds an operation by its full name, or by a short name that only one operation has.
    Result<OperationInfo> Find(string name);

    // scope: a scope that the transport already has (for example an HTTP request); else the routing opens one.
    Task<IMessageResult> SendAsync(object message, CancellationToken ct = default, IServiceProvider? scope = null);
}
