using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ABox.AppHost.Hosts;

internal sealed class ConsoleOutput(TextWriter output, TextWriter error)
{
    private static readonly JsonSerializerOptions indented = new(OperationJson.Options) { WriteIndented = true };

    public void Help(IReadOnlyList<OperationInfo> operations)
    {
        StringBuilder text = new StringBuilder("Operations:\n");
        foreach(OperationInfo operation in operations)
        {
            string values = string.Join(" ", operation.Parameters.Select(p =>
                p.Required ? $"--{p.Name} <{p.Type.Name}>" : $"[--{p.Name} <{p.Type.Name}>]"));
            text.Append($"  {OperationNames.Cli(operation.Name)} {values}".TrimEnd());
            text.Append(operation.Description is { } description ? $"\n      {description}\n" : "\n");
        }
        output.Write(text.ToString());
    }

    public void Error(Error failed)
    {
        error.WriteLine($"{failed.Code}: {failed.Message}");
    }

    public async Task ResultAsync(IMessageResult result)
    {
        if(result.Error is { } failed)
        {
            await error.WriteLineAsync($"{failed.Code}: {failed.Message}").ConfigureAwait(false);
        }
        else if(Text(result.Value) is { } text)
        {
            await output.WriteLineAsync(text).ConfigureAwait(false);
        }
    }

    private static string? Text(object? value)
    {
        return value switch
        {
            null or Unit => null,
            string text => text,
            _ when value.GetType().IsPrimitive || value is decimal => Convert.ToString(value, CultureInfo.InvariantCulture),
            _ => JsonSerializer.Serialize(value, value.GetType(), indented),
        };
    }
}
