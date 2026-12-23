namespace ABox.AppHost;

public sealed class OperationCall: IMessage<object?>
{
    internal OperationCall(BoundOperation operation, object?[] arguments)
    {
        Operation = operation;
        Arguments = arguments;
    }

    public string Name => Operation.Info.Name;

    public IReadOnlyDictionary<string, object?> Values => Enumerable.Range(0, Arguments.Length)
        .Where(index => Operation.Slots[index].Value is not null)
        .ToDictionary(index => Operation.Slots[index].Value!.Name, index => Arguments[index], StringComparer.OrdinalIgnoreCase);

    internal BoundOperation Operation { get; }

    internal object?[] Arguments { get; }
}
