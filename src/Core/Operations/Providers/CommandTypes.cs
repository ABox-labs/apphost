using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using ABox.Serialization;

namespace ABox.AppHost;

internal static class CommandTypes
{
    private const BindingFlags Statics = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    private static readonly MethodInfo readMethod = typeof(CommandTypes).GetMethod(nameof(Read), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static string NameOf(Type type, GroupRoot? root)
    {
        return OperationNames.Of(Static(type, "Group") as string ?? root?.GroupOf(type), TypeKeys.NameOf(type, typeof(ICommand)));
    }

    public static OperationInfo InfoOf(string name, Type type)
    {
        return new(
            name, type.GetCustomAttribute<DescriptionAttribute>()?.Description, ParametersOf(type), ResultOf(type),
            Static(type, "Effect") is Effect effect ? effect : Effect.Write);
    }

    public static Func<JsonObject, Result<object>> ReaderOf(Type type, ISerializer serializer)
    {
        Func<ISerializer, JsonObject, Result<object>> read = readMethod.MakeGenericMethod(type).CreateDelegate<Func<ISerializer, JsonObject, Result<object>>>();
        return values => read(serializer, values);
    }

    private static Result<object> Read<T>(ISerializer serializer, JsonObject values)
    {
        Result<T> read = serializer.FromJson<T>(values);
        return read.Error is { } error ? error : (object)read.Value!;
    }

    private static IReadOnlyList<OperationParameter> ParametersOf(Type type)
    {
        ConstructorInfo[] constructors = type.GetConstructors();
        if(constructors.Length == 1 && constructors[0].GetParameters() is { Length: > 0 } parameters)
        {
            return [.. parameters.Select(p => OperationParameter.Of(p, PropertyDescription(type, p.Name!)))];
        }
        return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite)
            .Select(p => new OperationParameter(p.Name, p.PropertyType, false, p.GetCustomAttribute<DescriptionAttribute>()?.Description))];
    }

    private static string? PropertyDescription(Type type, string name)
    {
        return type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
            ?.GetCustomAttribute<DescriptionAttribute>()?.Description;
    }

    private static object? Static(Type type, string name)
    {
        return type.GetProperty(name, Statics)?.GetValue(null);
    }

    private static Type ResultOf(Type type)
    {
        return type.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMessage<>))
            ?.GetGenericArguments()[0] ?? typeof(Unit);
    }
}
