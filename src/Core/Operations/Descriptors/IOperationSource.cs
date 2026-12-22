namespace ABox.AppHost;

// A descriptor: it binds operations to the methods of a library that knows nothing of AppHost.
public interface IOperationSource {
    void Describe(OperationSet set);
}
