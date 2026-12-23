namespace ABox.AppHost;

using System.Text.Json;

// The one name rule. The canonical name is "group/name" in kebab case, or "name" for an operation with no group. Each transport shows it in its own form.
public static class OperationNames {
    public static string Of(string? group, string name) =>
        string.IsNullOrEmpty(group) ? Kebab(name) : $"{Kebab(group)}/{Kebab(name)}";

    public static string Kebab(string name) => JsonNamingPolicy.KebabCaseLower.ConvertName(name);

    public static string Cli(string name) => name.Replace('/', ' ');

    // MCP tool names permit letters, digits, '_' and '-'.
    public static string Tool(string name) => name.Replace('/', '_');

    // Finds a name: the full name, else the short name (after '/') if only one operation has it.
    public static Result<string> Find(IReadOnlyCollection<string> names, string query) {
        if (names.FirstOrDefault(n => string.Equals(n, query, StringComparison.OrdinalIgnoreCase)) is { } full) {
            return full;
        }
        var matches = names.Where(n => string.Equals(ShortOf(n), query, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count switch {
            1 => matches[0],
            0 => Errors.Of(Errors.NotFound, $"The app has no operation '{query}'. The operations are: {List(names)}."),
            _ => Errors.Of(Errors.Ambiguous, $"'{query}' names more than one operation: {List(matches)}. Use the full name."),
        };
    }

    static string ShortOf(string name) => name[(name.LastIndexOf('/') + 1)..];

    static string List(IEnumerable<string> names) => string.Join(", ", names.Order(StringComparer.Ordinal));
}
