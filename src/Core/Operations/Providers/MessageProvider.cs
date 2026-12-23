namespace ABox.AppHost;

using ABox.Serialization;
using ABox.TypeScan;

// The default provider: each ICommand type of the type scan that has a handler is an operation.
// It is the last provider, and skips a command that a gateway lists: each command has one owner.
sealed class MessageProvider(ISerializer serializer, TypesOf types, Pipelines pipelines, GroupRoot? root = null, Gateway? gateway = null) : IOperationProvider {
    public void Describe(OperationSet set) {
        foreach (var type in types.Declared.Where(type => typeof(ICommand).IsAssignableFrom(type) && pipelines.Handles(type) && !set.Has(type))) {
            set.Add(type, root, serializer, gateway);
        }
    }
}
