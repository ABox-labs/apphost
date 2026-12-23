using ABox.Serialization;
using ABox.TypeScan;

namespace ABox.AppHost;

internal sealed class MessageProvider(ISerializer serializer, TypesOf types, Pipelines pipelines, GroupRoot? root = null, Gateway? gateway = null): IOperationProvider
{
    public void Describe(OperationSet set)
    {
        foreach(Type? type in types.Declared.Where(type => typeof(ICommand).IsAssignableFrom(type) && pipelines.Handles(type) && !set.Has(type)))
        {
            set.Add(type, root, serializer, gateway);
        }
    }
}
