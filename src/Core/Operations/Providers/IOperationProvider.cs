namespace ABox.AppHost;

// A provider lists operations: each one is a name and the method that it calls.
public interface IOperationProvider {
    void Describe(OperationSet set);
}

sealed class InlineProvider(Action<OperationSet> describe) : IOperationProvider {
    public void Describe(OperationSet set) => describe(set);
}
