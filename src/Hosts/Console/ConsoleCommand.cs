namespace ABox.AppHost.Hosts;

internal sealed record ConsoleCommand(bool IsHelp, Operation? Operation, Error? Error)
{
    public static ConsoleCommand Parse(string[] args, IOperationChannel channel)
    {
        CommandLine line = CommandLine.Parse(args);
        if(line.Words is [] or ["help"] || line.Options.ContainsKey("help"))
        {
            return new ConsoleCommand(true, null, null);
        }
        Result<OperationInfo> found = channel.Find(string.Join('/', line.Words));
        return found.Error is { } error
            ? new ConsoleCommand(false, null, error)
            : new ConsoleCommand(false, new Operation(found.Value.Name, OperationText.Values(found.Value, line.Options)), null);
    }
}
