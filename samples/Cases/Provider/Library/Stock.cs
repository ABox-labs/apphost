namespace Shop.Warehouse;

public sealed class Stock {
    readonly Dictionary<string, int> items = new() { ["apple"] = 3 };

    public int Add(string item, int count) => items[item] = Count(item) + count;

    public int Count(string item) => items.GetValueOrDefault(item);
}
