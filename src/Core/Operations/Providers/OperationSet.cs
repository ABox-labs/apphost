namespace ABox.AppHost;

using System.Reflection;
using ABox.Serialization;
using Microsoft.Extensions.DependencyInjection;

// The operations of all providers. Each full name has one target.
public sealed class OperationSet {
    readonly List<OperationEntry> entries = [];
    readonly IServiceProviderIsService? isService;

    internal OperationSet(IServiceProviderIsService? isService) {
        this.isService = isService;
    }

    internal IReadOnlyList<OperationEntry> Entries => entries;

    // Adds an operation that calls a delegate. A parameter of a registered service type comes from the scope;
    // a CancellationToken is the cancel of the send; each other parameter is an operation value.
    public OperationSet Add(string name, string? description, Delegate run, Effect effect = Effect.Write) {
        ArgumentNullException.ThrowIfNull(run);
        return Add(new OperationMethod(name, description, run.Method, run.Target, null, effect));
    }

    public OperationSet Add(string name, Delegate run) => Add(name, null, run);

    // Adds the methods of a type; the scope gives the instance. Without method names: if the type has [Operation]
    // methods, only those, with the values of the attribute; else each public method that it declares.
    // The group is the given name, else [Operations], else none.
    public OperationSet Expose(Type target, string? group = null, params string[] methods) {
        ArgumentNullException.ThrowIfNull(target);
        group ??= target.GetCustomAttribute<OperationsAttribute>()?.Group;
        foreach (var method in Select(target, methods)) {
            var attribute = method.GetCustomAttribute<OperationAttribute>();
            var name = OperationNames.Of(group, attribute?.Name ?? AsyncName(method.Name));
            Add(new OperationMethod(name, attribute?.Description, method, null, method.IsStatic ? null : target, attribute?.Effect ?? Effect.Write));
        }
        return this;
    }

    public OperationSet Expose<TTarget>(string? group = null, params string[] methods) where TTarget : class =>
        Expose(typeof(TTarget), group, methods);

    internal bool Has(Type message) => entries.Exists(entry => entry.Message == message);

    internal void Add(Type command, GroupRoot? root, ISerializer serializer, Gateway? gateway) =>
        Add(new OperationEntry(CommandTypes.InfoOf(CommandTypes.NameOf(command, root), command), command.FullName ?? command.Name, command,
            CommandTypes.ReaderOf(command, serializer), gateway));

    OperationSet Add(OperationMethod method) {
        var bound = BoundOperation.Of(method, isService);
        return Add(new OperationEntry(bound.Info, $"{method.Method.DeclaringType?.FullName}.{method.Method.Name}", typeof(OperationCall), bound.Bind));
    }

    OperationSet Add(OperationEntry entry) {
        if (entries.Find(e => string.Equals(e.Info.Name, entry.Info.Name, StringComparison.OrdinalIgnoreCase)) is { } same) {
            throw new InvalidOperationException(
                $"Two operations have the name '{entry.Info.Name}': {same.Target} and {entry.Target}. Give one of them a group, or set the group root of the commands.");
        }
        entries.Add(entry);
        return this;
    }

    static IEnumerable<MethodInfo> Select(Type target, string[] names) {
        var methods = target.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .ToList();
        if (names.Length == 0) {
            var marked = methods.Where(method => method.GetCustomAttribute<OperationAttribute>() is not null).ToList();
            return marked.Count > 0 ? marked : methods;
        }
        return names.Select(name => methods.Where(method => method.Name == name).ToList() switch {
            [var one] => one,
            [] => throw new InvalidOperationException($"{target.FullName} has no public method '{name}'."),
            _ => throw new InvalidOperationException($"{target.FullName} has more than one method '{name}'. An operation needs one method."),
        });
    }

    static string AsyncName(string name) => name.EndsWith("Async", StringComparison.Ordinal) ? name[..^5] : name;
}
