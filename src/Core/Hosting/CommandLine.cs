namespace ABox.AppHost;

public sealed record CommandLine(IReadOnlyList<string> Words, IReadOnlyDictionary<string, string?> Options)
{
    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        List<string> words = args.TakeWhile(a => !a.StartsWith('-')).ToList();
        Dictionary<string, string?> options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for(int i = words.Count; i < args.Count; i++)
        {
            if(args[i].Length <= 2 || !args[i].StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }
            string name = args[i][2..];
            int equals = name.IndexOf('=');
            if(equals >= 0)
            {
                options[name[..equals]] = name[(equals + 1)..];
            }
            else if(i + 1 < args.Count && args[i + 1] is not ['-', not (>= '0' and <= '9'), ..])
            {
                options[name] = args[++i];
            }
            else
            {
                options[name] = "true";
            }
        }
        return new CommandLine(words, options);
    }
}
