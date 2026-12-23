namespace ABox.AppHost;

using System.Text;

// The one name rule. The canonical name is "group/name" in kebab case, or "name" for an operation with no group. Each transport shows it in its own form.
public static class OperationNames {
    public static string Of(string? group, string name) =>
        string.IsNullOrEmpty(group) ? Kebab(name) : $"{Kebab(group)}/{Kebab(name)}";

    // The same rule as the keys of the serializer: "HTTPGet" is "http-get".
    public static string Kebab(string name) {
        var text = new StringBuilder();
        for (var i = 0; i < name.Length; i++) {
            var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
            if (i > 0 && char.IsUpper(name[i]) && char.IsLetterOrDigit(name[i - 1]) && (!char.IsUpper(name[i - 1]) || nextIsLower)) {
                text.Append('-');
            }
            text.Append(char.ToLowerInvariant(name[i]));
        }
        return text.ToString();
    }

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
