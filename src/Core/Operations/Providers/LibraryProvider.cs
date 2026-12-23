namespace ABox.AppHost;

// The provider method of a library that does not know AppHost: names, each with a delegate.
sealed class LibraryProvider(Func<IReadOnlyDictionary<string, Delegate>> list) : IOperationProvider {
    public void Describe(OperationSet set) {
        foreach (var (name, run) in list()) {
            set.Add(name, run);
        }
    }
}
