using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ABox.AppHost.Generators;

internal abstract class Discovery
{
    public sealed class Messages(string? groupRoot): Discovery
    {
        public string? GroupRoot => groupRoot;
    }

    public sealed class Methods(IReadOnlyList<MethodEntry> entries): Discovery
    {
        public IReadOnlyList<MethodEntry> Entries => entries;
    }

    public sealed class Provider(string name): Discovery
    {
        public string Name => name;
    }
}

internal sealed class Manifest
{
    private static readonly string[] discoveryKeys = ["groupRoot", "methods", "provider"];
    private static readonly string[] keys = ["hostedApp", "hosts", "setup", "discovery"];

    public IReadOnlyList<string>? Hosts { get; private set; }
    public string? Setup { get; private set; }
    public string? HostedApp { get; private set; }
    public Discovery Discovery { get; private set; } = new Discovery.Messages(null);

    public static Manifest Read(string text)
    {
        if(new JsonReader(text).ReadDocument() is not Dictionary<string, object?> root)
        {
            throw new FormatException("The manifest must be a JSON object.");
        }
        if(root.Keys.FirstOrDefault(key => key != "$schema" && !keys.Contains(key)) is { } unknown)
        {
            throw new FormatException($"The key \"{unknown}\" is not known. The keys are: {string.Join(", ", keys)}.");
        }
        return new Manifest
        {
            Hosts = root.TryGetValue("hosts", out object? hosts) ? Strings(hosts, "hosts") : null,
            Setup = Text(root, "setup"),
            HostedApp = Text(root, "hostedApp"),
            Discovery = root.TryGetValue("discovery", out object? discovery) ? DiscoveryOf(discovery) : new Discovery.Messages(null),
        };
    }

    private static List<string> Strings(object? value, string name)
    {
        List<string> result = new List<string>();
        if(value is not List<object?> items)
            throw new FormatException($"\"{name}\" must be a list of strings.");
        foreach(object? item in items)
        {
            result.Add(item as string ?? throw new FormatException($"\"{name}\" must be a list of strings."));
        }
        return result;
    }

    private static string? Text(Dictionary<string, object?> root, string name)
    {
        return !root.TryGetValue(name, out object? value) ? null
            : value is string { Length: > 0 } text ? text
            : throw new FormatException($"\"{name}\" must be a string.");
    }

    private static Discovery DiscoveryOf(object? value)
    {
        if(value is not Dictionary<string, object?> members || members.Count > 1 || members.Keys.Any(key => !discoveryKeys.Contains(key)))
        {
            throw new FormatException($"\"discovery\" must be an object with one of these keys: {string.Join(", ", discoveryKeys)}.");
        }
        return members.TryGetValue("methods", out object? methods) ? new Discovery.Methods(Targets(methods))
            : Text(members, "provider") is { } provider ? new Discovery.Provider(provider)
            : new Discovery.Messages(Text(members, "groupRoot"));
    }

    private static List<MethodEntry> Targets(object? value)
    {
        return value switch
        {
            List<object?> => [.. Strings(value, "methods").Select(target => new MethodEntry(null, target))],
            Dictionary<string, object?> groups => [.. groups.SelectMany(group =>
            (group.Value is string one ? [one] : Strings(group.Value, "methods." + group.Key)).Select(target => new MethodEntry(group.Key, target)))],
            _ => throw new FormatException("\"methods\" must be a list of strings, or an object with a group name and its targets."),
        };
    }

    private sealed class JsonReader(string text)
    {
        private int at;

        public object? ReadDocument()
        {
            object? value = ReadValue();
            Space();
            if(at < text.Length)
                throw Fail("text after the end");
            return value;
        }

        private object? ReadValue()
        {
            Space();
            if(at >= text.Length)
                throw Fail("the end of the text");
            switch(text[at])
            {
                case '{':
                    return ReadObject();
                case '[':
                    return ReadList();
                case '"':
                    return ReadString();
                default:
                    return ReadWord();
            }
        }

        private Dictionary<string, object?> ReadObject()
        {
            Dictionary<string, object?> result = new Dictionary<string, object?>(StringComparer.Ordinal);
            at++;
            Space();
            if(Take('}'))
                return result;
            do
            {
                Space();
                if(at >= text.Length || text[at] != '"')
                    throw Fail("a name");
                string name = ReadString();
                Space();
                if(!Take(':'))
                    throw Fail("':'");
                result[name] = ReadValue();
                Space();
            } while(Take(','));
            if(!Take('}'))
                throw Fail("'}'");
            return result;
        }

        private List<object?> ReadList()
        {
            List<object?> result = new List<object?>();
            at++;
            Space();
            if(Take(']'))
                return result;
            do
            {
                result.Add(ReadValue());
                Space();
            } while(Take(','));
            if(!Take(']'))
                throw Fail("']'");
            return result;
        }

        private string ReadString()
        {
            StringBuilder result = new StringBuilder();
            at++;
            while(at < text.Length && text[at] != '"')
            {
                char c = text[at++];
                if(c != '\\')
                {
                    result.Append(c);
                    continue;
                }
                if(at >= text.Length)
                    break;
                char escape = text[at++];
                switch(escape)
                {
                    case 'n':
                        result.Append('\n');
                        break;
                    case 't':
                        result.Append('\t');
                        break;
                    case 'r':
                        result.Append('\r');
                        break;
                    case 'b':
                        result.Append('\b');
                        break;
                    case 'f':
                        result.Append('\f');
                        break;
                    case 'u' when at + 4 <= text.Length:
                        result.Append((char)int.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;
                    default:
                        result.Append(escape);
                        break;
                }
            }
            if(!Take('"'))
                throw Fail("'\"'");
            return result.ToString();
        }

        private object? ReadWord()
        {
            int start = at;
            while(at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '-' or '+' or '.'))
                at++;
            string word = text.Substring(start, at - start);
            if(word.Length == 0)
                throw Fail("a value");
            return word == "null" ? null : word;
        }

        private void Space()
        {
            while(at < text.Length && char.IsWhiteSpace(text[at]))
                at++;
        }

        private bool Take(char c)
        {
            if(at < text.Length && text[at] == c)
            {
                at++;
                return true;
            }
            return false;
        }

        private FormatException Fail(string expected)
        {
            return new($"Expected {expected} at position {at}.");
        }
    }
}
