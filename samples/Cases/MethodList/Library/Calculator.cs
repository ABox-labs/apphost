namespace Shop.Pricing;

public sealed class Calculator {
    public decimal Total(decimal price, int count) => price * count;

    public decimal Discount(decimal price, decimal percent) => price - price * percent / 100;

    // The manifest does not list this method, so no host can call it.
    public decimal Round(decimal price) => decimal.Round(price, 2);
}
