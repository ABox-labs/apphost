namespace ABox.AppHost;

internal sealed record GroupRoot(string Namespace)
{
    public string? GroupOf(Type type)
    {
        return type.Namespace is { } space && space.StartsWith(Namespace + ".", StringComparison.Ordinal)
            ? space[(Namespace.Length + 1)..].Split('.')[0]
            : null;
    }
}
