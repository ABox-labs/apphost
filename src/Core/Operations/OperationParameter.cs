using System.ComponentModel;
using System.Reflection;

namespace ABox.AppHost;

public sealed record OperationParameter(string Name, Type Type, bool Required, string? Description = null)
{
    internal static OperationParameter Of(ParameterInfo parameter, string? description = null)
    {
        return new(
            parameter.Name!, parameter.ParameterType, !parameter.HasDefaultValue && !IsNullable(parameter),
            parameter.GetCustomAttribute<DescriptionAttribute>()?.Description ?? description);
    }

    private static bool IsNullable(ParameterInfo parameter)
    {
        return parameter.ParameterType.IsValueType
            ? Nullable.GetUnderlyingType(parameter.ParameterType) is not null
            : new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable;
    }
}
