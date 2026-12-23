namespace Shop.Warehouse;

// The library lists its operations in code. It uses only .NET types.
public static class Operations {
    public static IReadOnlyDictionary<string, Delegate> All() {
        var stock = new Stock();
        return new Dictionary<string, Delegate> {
            ["stock/add"] = stock.Add,
            ["stock/count"] = stock.Count,
        };
    }
}
