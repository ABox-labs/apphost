using ABox.Messages.Contracts;

namespace Lib.Features.Doors;

public sealed record Leave(string Name) : ICommand<Left>;

public sealed record Left(string Text) : IResponse;

public sealed class LeaveHandler : IHandler<Leave, Left> {
    public TriggerScope? Scope => null;

    public int Priority => 0;

    public Task<Result<Left>> HandleAsync(IEnvelope<Leave> envelope) =>
        Task.FromResult<Result<Left>>(new Left($"Bye {envelope.Message.Name}"));
}
