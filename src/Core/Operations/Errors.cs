namespace ABox.AppHost;

public static class Errors
{
    public const string NotFound = "operation.not_found";
    public const string Ambiguous = "operation.ambiguous";
    public const string NotValid = "operation.not_valid";
    public const string NotExposed = "operation.not_exposed";
    public const string Failed = "operation.failed";
    public const string NoHandler = "message.no_handler";
    public const string Fault = "Fault";
    public const string NotRunning = "app.not_running";
    private const string ValueNotValid = "value.not_valid";

    public static Error Of(string code, string message)
    {
        return new(code, message);
    }

    public static int ExitCode(Error error)
    {
        return IsCallerError(error) ? 2 : 1;
    }

    public static int HttpStatus(Error error)
    {
        return error.Code switch
        {
            NoHandler or Failed or Fault => 500,
            NotRunning => 503,
            _ when error.Code.EndsWith(".not_found", StringComparison.Ordinal) => 404,
            _ => 400,
        };
    }

    private static bool IsCallerError(Error error)
    {
        return error.Code is NotFound or Ambiguous or NotValid or ValueNotValid
            || error.Code.EndsWith(".not_found", StringComparison.Ordinal)
            || error.Code.EndsWith(".ambiguous", StringComparison.Ordinal);
    }
}
