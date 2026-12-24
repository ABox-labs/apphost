using System.Reflection;
using ABox.Messages.Catalog;
using ABox.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

public sealed class OperationSet
{
    private readonly List<OperationEntry> entries = [];
    private readonly IServiceProviderIsService? isService;

    internal OperationSet(IServiceProviderIsService? isService)
    {
        this.isService = isService;
    }

    internal IReadOnlyList<OperationEntry> Entries => entries;

    public OperationSet Add(string name, string? description, Delegate run, Effect effect = Effect.Write)
    {
        ArgumentNullException.ThrowIfNull(run);
        return Add(new OperationMethod(name, description, run.Method, run.Target, null, effect));
    }

    public OperationSet Add(string name, Delegate run)
    {
        return Add(name, null, run);
    }

    public OperationSet Expose(Type target, string? group = null, params string[] methods)
    {
        ArgumentNullException.ThrowIfNull(target);
        group ??= target.GetCustomAttribute<OperationsAttribute>()?.Group;
        foreach(MethodInfo method in Select(target, methods))
        {
            OperationAttribute? attribute = method.GetCustomAttribute<OperationAttribute>();
            string name = OperationNames.Of(group, attribute?.Name ?? AsyncName(method.Name));
            Add(new OperationMethod(name, attribute?.Description, method, null, method.IsStatic ? null : target, attribute?.Effect ?? Effect.Write));
        }
        return this;
    }

    public OperationSet Expose<TTarget>(string? group = null, params string[] methods) where TTarget : class
    {
        return Expose(typeof(TTarget), group, methods);
    }

    internal bool Has(Type message)
    {
        return entries.Exists(entry => entry.Message == message);
    }

    internal void Add(MessageEntry command, GroupRoot? root, ISerializer serializer, Gateway? gateway)
    {
        Add(new OperationEntry(CommandTypes.InfoOf(command, root), command.Message.FullName ?? command.Message.Name, command.Message,
            CommandTypes.ReaderOf(command.Message, serializer), gateway));
    }

    private OperationSet Add(OperationMethod method)
    {
        BoundOperation bound = BoundOperation.Of(method, isService);
        return Add(new OperationEntry(bound.Info, $"{method.Method.DeclaringType?.FullName}.{method.Method.Name}", typeof(OperationCall), bound.Bind));
    }

    private OperationSet Add(OperationEntry entry)
    {
        if(entries.Find(e => string.Equals(e.Info.Name, entry.Info.Name, StringComparison.OrdinalIgnoreCase)) is { } same)
        {
            throw new InvalidOperationException(
                $"Two operations have the name '{entry.Info.Name}': {same.Target} and {entry.Target}. Give one of them a group, or set the group root of the commands.");
        }
        entries.Add(entry);
        return this;
    }

    private static IEnumerable<MethodInfo> Select(Type target, string[] names)
    {
        List<MethodInfo> methods = target.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .ToList();
        if(names.Length == 0)
        {
            List<MethodInfo> marked = methods.Where(method => method.GetCustomAttribute<OperationAttribute>() is not null).ToList();
            return marked.Count > 0 ? marked : methods;
        }
        return names.Select(name => methods.Where(method => method.Name == name).ToList() switch
        {
            [var one] => one,
            [] => throw new InvalidOperationException($"{target.FullName} has no public method '{name}'."),
            _ => throw new InvalidOperationException($"{target.FullName} has more than one method '{name}'. An operation needs one method."),
        });
    }

    private static string AsyncName(string name)
    {
        return name.EndsWith("Async", StringComparison.Ordinal) ? name[..^5] : name;
    }
}
