namespace ABox.AppHost;

using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using ABox.Serialization;

// A command type as an operation: its name, its description, and the conversion of the values.
// The type is the one definition of the operation for all hosts.
static class CommandTypes {
    const BindingFlags Statics = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    static readonly MethodInfo ReadMethod = typeof(CommandTypes).GetMethod(nameof(Read), BindingFlags.NonPublic | BindingFlags.Static)!;

    // The group is the static Group of the type, else the part of the namespace below the group root, else none.
    public static string NameOf(Type type, GroupRoot? root) =>
        OperationNames.Of(Static(type, "Group") as string ?? root?.GroupOf(type), TypeKeys.NameOf(type, typeof(ICommand)));

    // The static Effect of the type gives the effect. Without one, the command writes.
    public static OperationInfo InfoOf(string name, Type type) => new(
        name, type.GetCustomAttribute<DescriptionAttribute>()?.Description, ParametersOf(type), ResultOf(type),
        Static(type, "Effect") is Effect effect ? effect : Effect.Write);

    public static Func<JsonObject, Result<object>> ReaderOf(Type type, ISerializer serializer) {
        var read = ReadMethod.MakeGenericMethod(type).CreateDelegate<Func<ISerializer, JsonObject, Result<object>>>();
        return values => read(serializer, values);
    }

    static Result<object> Read<T>(ISerializer serializer, JsonObject values) {
        var read = serializer.FromJson<T>(values);
        return read.Error is { } error ? error : (object)read.Value!;
    }

    // The values: the parameters of the one public constructor, else the public settable properties.
    static IReadOnlyList<OperationParameter> ParametersOf(Type type) {
        var constructors = type.GetConstructors();
        if (constructors.Length == 1 && constructors[0].GetParameters() is { Length: > 0 } parameters) {
            return [.. parameters.Select(p => OperationParameter.Of(p, PropertyDescription(type, p.Name!)))];
        }
        return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite)
            .Select(p => new OperationParameter(p.Name, p.PropertyType, false, p.GetCustomAttribute<DescriptionAttribute>()?.Description))];
    }

    static string? PropertyDescription(Type type, string name) =>
        type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
            ?.GetCustomAttribute<DescriptionAttribute>()?.Description;

    static object? Static(Type type, string name) => type.GetProperty(name, Statics)?.GetValue(null);

    static Type ResultOf(Type type) => type.GetInterfaces()
        .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMessage<>))
        ?.GetGenericArguments()[0] ?? typeof(Unit);
}
