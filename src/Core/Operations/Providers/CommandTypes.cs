using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using ABox.Messages.Catalog;
using ABox.Serialization;

namespace ABox.AppHost;

internal static class CommandTypes
{
    private static readonly MethodInfo readMethod = typeof(CommandTypes).GetMethod(nameof(Read), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static OperationInfo InfoOf(MessageEntry command, GroupRoot? root)
    {
        return new(
            NameOf(command, root), command.Message.GetCustomAttribute<DescriptionAttribute>()?.Description, ParametersOf(command.Message),
            command.Response ?? typeof(Unit), command.Effect);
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

    private static string NameOf(MessageEntry command, GroupRoot? root)
    {
        return command.Key == MessageKeys.Of(command.Message)
            ? OperationNames.Of(root?.GroupOf(command.Message), MessageKeys.NameOf(command.Key))
            : command.Key;
    }
}
