using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ABox.AppHost.Generators;

// How AppHost finds the operations of the app. The manifest selects one kind.
abstract class Discovery {
    // The default: each handled command of ABox.Messages.
    public sealed class Messages(string? groupRoot) : Discovery {
        public string? GroupRoot => groupRoot;
    }

    // Each entry names a type or a method. The group is null for an entry with no group.
    public sealed class Methods(IReadOnlyList<(string? Group, string Target)> entries) : Discovery {
        public IReadOnlyList<(string? Group, string Target)> Entries => entries;
    }

    // A class or a method that lists the operations in code.
    public sealed class Provider(string name) : Discovery {
        public string Name => name;
    }
}

// The manifest apphost.json: the app, the hosts in the artifact, the setup and the discovery.
sealed class Manifest {
    static readonly string[] DiscoveryKeys = ["groupRoot", "methods", "provider"];
    static readonly string[] Keys = ["hostedApp", "hosts", "setup", "discovery"];

    public IReadOnlyList<string>? Hosts { get; private set; }
    public string? Setup { get; private set; }
    public string? HostedApp { get; private set; }
    public Discovery Discovery { get; private set; } = new Discovery.Messages(null);

    // Reads the manifest. A netstandard2.0 generator has no JSON library, so a small reader reads it.
    public static Manifest Read(string text) {
        if (new JsonReader(text).ReadDocument() is not Dictionary<string, object?> root) {
            throw new FormatException("The manifest must be a JSON object.");
        }
        // A key that nothing reads is an error, so that no part of the manifest is ignored.
        if (root.Keys.FirstOrDefault(key => key != "$schema" && !Keys.Contains(key)) is { } unknown) {
            throw new FormatException($"The key \"{unknown}\" is not known. The keys are: {string.Join(", ", Keys)}.");
        }
        return new Manifest {
            Hosts = root.TryGetValue("hosts", out var hosts) ? Strings(hosts, "hosts") : null,
            Setup = Text(root, "setup"),
            HostedApp = Text(root, "hostedApp"),
            Discovery = root.TryGetValue("discovery", out var discovery) ? DiscoveryOf(discovery) : new Discovery.Messages(null),
        };
    }

    static List<string> Strings(object? value, string name) {
        var result = new List<string>();
        if (value is not List<object?> items) throw new FormatException($"\"{name}\" must be a list of strings.");
        foreach (var item in items) {
            result.Add(item as string ?? throw new FormatException($"\"{name}\" must be a list of strings."));
        }
        return result;
    }

    static string? Text(Dictionary<string, object?> root, string name) =>
        !root.TryGetValue(name, out var value) ? null
        : value is string { Length: > 0 } text ? text
        : throw new FormatException($"\"{name}\" must be a string.");

    // "discovery" has one key at most: the key selects the kind.
    static Discovery DiscoveryOf(object? value) {
        if (value is not Dictionary<string, object?> members || members.Count > 1 || members.Keys.Any(key => !DiscoveryKeys.Contains(key))) {
            throw new FormatException($"\"discovery\" must be an object with one of these keys: {string.Join(", ", DiscoveryKeys)}.");
        }
        return members.TryGetValue("methods", out var methods) ? new Discovery.Methods(Targets(methods))
            : Text(members, "provider") is { } provider ? new Discovery.Provider(provider)
            : new Discovery.Messages(Text(members, "groupRoot"));
    }

    // "methods" is a list of targets with no group, or an object: a group name, and one target or a list of targets.
    static List<(string?, string)> Targets(object? value) => value switch {
        List<object?> => [.. Strings(value, "methods").Select(target => ((string?)null, target))],
        Dictionary<string, object?> groups => [.. groups.SelectMany(group =>
            (group.Value is string one ? [one] : Strings(group.Value, "methods." + group.Key)).Select(target => ((string?)group.Key, target)))],
        _ => throw new FormatException("\"methods\" must be a list of strings, or an object with a group name and its targets."),
    };

    // Objects, lists, strings, numbers, true, false and null. Comments are not JSON and are an error.
    sealed class JsonReader(string text) {
        int at;

        public object? ReadDocument() {
            var value = ReadValue();
            Space();
            if (at < text.Length) throw Fail("text after the end");
            return value;
        }

        object? ReadValue() {
            Space();
            if (at >= text.Length) throw Fail("the end of the text");
            switch (text[at]) {
                case '{': return ReadObject();
                case '[': return ReadList();
                case '"': return ReadString();
                default: return ReadWord();
            }
        }

        Dictionary<string, object?> ReadObject() {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            at++;
            Space();
            if (Take('}')) return result;
            do {
                Space();
                if (at >= text.Length || text[at] != '"') throw Fail("a name");
                var name = ReadString();
                Space();
                if (!Take(':')) throw Fail("':'");
                result[name] = ReadValue();
                Space();
            } while (Take(','));
            if (!Take('}')) throw Fail("'}'");
            return result;
        }

        List<object?> ReadList() {
            var result = new List<object?>();
            at++;
            Space();
            if (Take(']')) return result;
            do {
                result.Add(ReadValue());
                Space();
            } while (Take(','));
            if (!Take(']')) throw Fail("']'");
            return result;
        }

        string ReadString() {
            var result = new StringBuilder();
            at++;
            while (at < text.Length && text[at] != '"') {
                var c = text[at++];
                if (c != '\\') {
                    result.Append(c);
                    continue;
                }
                if (at >= text.Length) break;
                var escape = text[at++];
                switch (escape) {
                    case 'n': result.Append('\n'); break;
                    case 't': result.Append('\t'); break;
                    case 'r': result.Append('\r'); break;
                    case 'b': result.Append('\b'); break;
                    case 'f': result.Append('\f'); break;
                    case 'u' when at + 4 <= text.Length:
                        result.Append((char)int.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;
                    default: result.Append(escape); break;
                }
            }
            if (!Take('"')) throw Fail("'\"'");
            return result.ToString();
        }

        object? ReadWord() {
            var start = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '-' or '+' or '.')) at++;
            var word = text.Substring(start, at - start);
            if (word.Length == 0) throw Fail("a value");
            return word == "null" ? null : word;
        }

        void Space() {
            while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
        }

        bool Take(char c) {
            if (at < text.Length && text[at] == c) {
                at++;
                return true;
            }
            return false;
        }

        FormatException Fail(string expected) => new($"Expected {expected} at position {at}.");
    }
}
