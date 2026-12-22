namespace ABox.AppHost;

// The message of an operation that calls a method: the bound plan and its values. It goes through the bus like any message,
// so the pipeline stages run on it.
public sealed class OperationCall : IMessage<object?> {
    internal OperationCall(BoundOperation operation, object?[] arguments) {
        Operation = operation;
        Arguments = arguments;
    }

    public string Name => Operation.Info.Name;

    // The bound operation values by parameter name: what a validation stage reads.
    public IReadOnlyDictionary<string, object?> Values => Operation.Slots
        .Select((slot, i) => (slot, i))
        .Where(pair => pair.slot.Value is not null)
        .ToDictionary(pair => pair.slot.Value!.Name, pair => Arguments[pair.i], StringComparer.OrdinalIgnoreCase);

    internal BoundOperation Operation { get; }

    internal object?[] Arguments { get; }
}
