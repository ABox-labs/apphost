namespace ABox.AppHost;

using System.ComponentModel;
using System.Reflection;

// An operation as a host sees it. Each host maps the effect to its own form, for example the HTTP method.
public sealed record OperationInfo(
    string Name, string? Description, IReadOnlyList<OperationParameter> Parameters, Type Result, Effect Effect = Effect.Write);

public sealed record OperationParameter(string Name, Type Type, bool Required, string? Description = null) {
    // The value of a method or constructor parameter. It is required if it has no default value and cannot be null.
    internal static OperationParameter Of(ParameterInfo parameter, string? description = null) => new(
        parameter.Name!, parameter.ParameterType, !parameter.HasDefaultValue && !IsNullable(parameter),
        parameter.GetCustomAttribute<DescriptionAttribute>()?.Description ?? description);

    static bool IsNullable(ParameterInfo parameter) => parameter.ParameterType.IsValueType
        ? Nullable.GetUnderlyingType(parameter.ParameterType) is not null
        : new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable;
}
