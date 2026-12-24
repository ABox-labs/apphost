using ABox.Messages.Catalog;
using ABox.Serialization;

namespace ABox.AppHost;

internal sealed class MessageProvider(ISerializer serializer, MessageCatalog messages, Gateway? gateway = null): IOperationProvider
{
    public void Describe(OperationSet set)
    {
        foreach(MessageEntry command in messages.Of<ICommand>().Where(command => command.HasHandler && !set.Has(command.Message)))
        {
            set.Add(command, serializer, gateway);
        }
    }
}
