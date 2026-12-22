namespace ABox.AppHost.Hosts;

// The command line as one of three things: a request for help, an operation, or an error.
sealed record ConsoleCommand(bool IsHelp, Operation? Operation, Error? Error) {
    public static ConsoleCommand Parse(string[] args, IOperationChannel channel) {
        var line = CommandLine.Parse(args);
        if (line.Words is [] or ["help"] || line.Options.ContainsKey("help")) {
            return new ConsoleCommand(true, null, null);
        }
        var found = channel.Find(string.Join('/', line.Words));
        return found.Error is { } error
            ? new ConsoleCommand(false, null, error)
            : new ConsoleCommand(false, new Operation(found.Value.Name, OperationText.Values(found.Value, line.Options)), null);
    }
}
