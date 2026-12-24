using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using ABox.Serialization.Converters.Json;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.AppHost;

internal enum SlotKind
{
    Value,
    Service,
    Cancel,
}

internal sealed record Slot(SlotKind Kind, ParameterInfo Parameter, OperationParameter? Value);

internal sealed record OperationMethod(string Name, string? Description, MethodInfo Method, object? Target, Type? Service, Effect Effect);

internal sealed class BoundOperation
{
    private BoundOperation(OperationMethod method, IReadOnlyList<Slot> slots, OperationInfo info)
    {
        Method = method;
        Slots = slots;
        Info = info;
    }

    public OperationMethod Method { get; }
    public IReadOnlyList<Slot> Slots { get; }
    public OperationInfo Info { get; }

    public static BoundOperation Of(OperationMethod method, IServiceProviderIsService? isService)
    {
        List<Slot> slots = method.Method.GetParameters().Select(parameter =>
        {
            if(parameter.ParameterType == typeof(CancellationToken))
            {
                return new Slot(SlotKind.Cancel, parameter, null);
            }
            if(!IsSimple(parameter.ParameterType) && isService?.IsService(parameter.ParameterType) == true)
            {
                return new Slot(SlotKind.Service, parameter, null);
            }
            return new Slot(SlotKind.Value, parameter, OperationParameter.Of(parameter));
        }).ToList();
        OperationInfo info = new OperationInfo(method.Name, method.Description,
            [.. slots.Where(s => s.Value is not null).Select(s => s.Value!)], ResultOf(method.Method.ReturnType), method.Effect);
        return new BoundOperation(method, slots, info);
    }

    public Result<object> Bind(JsonObject values)
    {
        object?[] arguments = new object?[Slots.Count];
        for(int i = 0; i < Slots.Count; i++)
        {
            if(Slots[i].Value is not { } value)
            {
                continue;
            }
            Result<object?> bound = BindValue(value, values, Slots[i].Parameter);
            if(bound.Error is { } error)
            {
                return error;
            }
            arguments[i] = bound.Value;
        }
        return new OperationCall(this, arguments);
    }

    private static Result<object?> BindValue(OperationParameter value, JsonObject values, ParameterInfo parameter)
    {
        KeyValuePair<string, JsonNode?> found = values.FirstOrDefault(pair => string.Equals(pair.Key, value.Name, StringComparison.OrdinalIgnoreCase));
        if(found.Key is null)
        {
            if(value.Required)
            {
                return Errors.Of(Errors.NotValid, $"The operation needs the value '{value.Name}'.");
            }
            return parameter.HasDefaultValue ? parameter.DefaultValue : null;
        }
        if(found.Value is null)
        {
            return value.Type.IsValueType && Nullable.GetUnderlyingType(value.Type) is null
                ? Errors.Of(Errors.NotValid, $"The value '{value.Name}' must not be null.")
                : default(Result<object?>);
        }
        try
        {
            return found.Value.Deserialize(value.Type, readOptions);
        }
        catch(Exception e) when(e is JsonException or NotSupportedException or FormatException or InvalidOperationException)
        {
            return Errors.Of(Errors.NotValid, $"The value '{value.Name}' is not valid: {e.Message}");
        }
    }

    private static readonly JsonSerializerOptions readOptions = new JsonFormat().ReadOptions;

    private static bool IsSimple(Type type)
    {
        Type target = Nullable.GetUnderlyingType(type) ?? type;
        return target.IsPrimitive || target.IsEnum || target == typeof(string) || target == typeof(decimal)
            || target == typeof(DateTime) || target == typeof(DateTimeOffset) || target == typeof(Guid) || target == typeof(TimeSpan);
    }

    public async Task<object?> InvokeAsync(object?[] values, IServiceProvider services, CancellationToken ct)
    {
        object?[] arguments = new object?[Slots.Count];
        for(int i = 0; i < Slots.Count; i++)
        {
            arguments[i] = Slots[i].Kind switch
            {
                SlotKind.Service => services.GetRequiredService(Slots[i].Parameter.ParameterType),
                SlotKind.Cancel => ct,
                _ => values[i],
            };
        }
        object? target = Method.Service is { } service ? services.GetRequiredService(service) : Method.Target;
        object? returned;
        try
        {
            returned = Method.Method.Invoke(target, arguments);
        }
        catch(TargetInvocationException e) when(e.InnerException is { } inner)
        {
            ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }
        return await Unwrap(returned).ConfigureAwait(false);
    }

    private static async Task<object?> Unwrap(object? returned)
    {
        switch(returned)
        {
            case Task task:
                await task.ConfigureAwait(false);
                return task.GetType().IsGenericType ? task.GetType().GetProperty("Result")!.GetValue(task) : null;
            case ValueTask valueTask:
                await valueTask.ConfigureAwait(false);
                return null;
            case not null when returned.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(ValueTask<>):
                Task asTask = (Task)type.GetMethod(nameof(ValueTask<int>.AsTask))!.Invoke(returned, null)!;
                return await Unwrap(asTask).ConfigureAwait(false);
            default:
                return returned;
        }
    }

    private static Type ResultOf(Type returns)
    {
        return returns == typeof(void) || returns == typeof(Task) || returns == typeof(ValueTask) ? typeof(Unit)
            : returns.IsGenericType && (returns.GetGenericTypeDefinition() == typeof(Task<>) || returns.GetGenericTypeDefinition() == typeof(ValueTask<>))
                ? returns.GetGenericArguments()[0]
            : returns;
    }
}
