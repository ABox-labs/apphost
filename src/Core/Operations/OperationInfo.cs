namespace ABox.AppHost;

public sealed record OperationInfo(
    string Name, string? Description, IReadOnlyList<OperationParameter> Parameters, Type Result, Effect Effect = Effect.Write);
