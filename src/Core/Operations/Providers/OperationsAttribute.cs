namespace ABox.AppHost;

[AttributeUsage(AttributeTargets.Class)]
public sealed class OperationsAttribute(string group): Attribute
{
    public string Group { get; } = group;
}
