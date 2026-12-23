namespace ABox.AppHost;

// The namespace above the groups of the commands. The group of a command is the first part of its namespace below the root:
// with the root "Shop.Features", Shop.Features.Orders.Place is in the group "orders".
sealed record GroupRoot(string Namespace) {
    public string? GroupOf(Type type) =>
        type.Namespace is { } space && space.StartsWith(Namespace + ".", StringComparison.Ordinal)
            ? space[(Namespace.Length + 1)..].Split('.')[0]
            : null;
}
