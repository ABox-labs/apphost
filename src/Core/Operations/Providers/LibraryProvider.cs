namespace ABox.AppHost;

internal sealed class LibraryProvider(Func<IReadOnlyDictionary<string, Delegate>> list): IOperationProvider
{
    public void Describe(OperationSet set)
    {
        foreach((string? name, Delegate? run) in list())
        {
            set.Add(name, run);
        }
    }
}
