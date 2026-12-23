namespace Shop.Warehouse;

public sealed class Stock
{
    private readonly Dictionary<string, int> items = new() { ["apple"] = 3 };

    public int Add(string item, int count)
    {
        return items[item] = Count(item) + count;
    }

    public int Count(string item)
    {
        return items.GetValueOrDefault(item);
    }
}
