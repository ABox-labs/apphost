namespace Shop.Warehouse;

public static class Operations
{
    public static IReadOnlyDictionary<string, Delegate> All()
    {
        Stock stock = new Stock();
        return new Dictionary<string, Delegate>
        {
            ["stock/add"] = stock.Add,
            ["stock/count"] = stock.Count,
        };
    }
}
