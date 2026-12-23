namespace ABox.AppHost;

[AttributeUsage(AttributeTargets.Method)]
public sealed class OperationAttribute(string? description = null): Attribute
{
    public string? Description { get; } = description;
    public string? Name { get; init; }
    public Effect Effect { get; init; } = Effect.Write;
}
