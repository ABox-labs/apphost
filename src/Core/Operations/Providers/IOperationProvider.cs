namespace ABox.AppHost;

public interface IOperationProvider
{
    void Describe(OperationSet set);
}

internal sealed class InlineProvider(Action<OperationSet> describe): IOperationProvider
{
    public void Describe(OperationSet set)
    {
        describe(set);
    }
}
