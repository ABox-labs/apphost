using System.Text.Json;

namespace ABox.AppHost;

public static class OperationNames
{
    public static string Of(string? group, string name)
    {
        return string.IsNullOrEmpty(group) ? Kebab(name) : $"{Kebab(group)}/{Kebab(name)}";
    }

    internal static string Kebab(string name)
    {
        return JsonNamingPolicy.KebabCaseLower.ConvertName(name);
    }

    public static string Cli(string name)
    {
        return name.Replace('/', ' ');
    }

    public static string Tool(string name)
    {
        return name.Replace('/', '_');
    }

    internal static Result<string> Find(IReadOnlyCollection<string> names, string query)
    {
        if(names.FirstOrDefault(n => string.Equals(n, query, StringComparison.OrdinalIgnoreCase)) is { } full)
        {
            return full;
        }
        List<string> matches = names.Where(n => string.Equals(ShortOf(n), query, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count switch
        {
            1 => matches[0],
            0 => Errors.Of(Errors.NotFound, $"The app has no operation '{query}'. The operations are: {List(names)}."),
            _ => Errors.Of(Errors.Ambiguous, $"'{query}' names more than one operation: {List(matches)}. Use the full name."),
        };
    }

    private static string ShortOf(string name)
    {
        return name[(name.LastIndexOf('/') + 1)..];
    }

    private static string List(IEnumerable<string> names)
    {
        return string.Join(", ", names.Order(StringComparer.Ordinal));
    }
}
