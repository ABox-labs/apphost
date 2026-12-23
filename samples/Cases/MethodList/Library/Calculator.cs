namespace Shop.Pricing;

public sealed class Calculator
{
    public decimal Total(decimal price, int count)
    {
        return price * count;
    }

    public decimal Discount(decimal price, decimal percent)
    {
        return price - price * percent / 100;
    }

    public decimal Round(decimal price)
    {
        return decimal.Round(price, 2);
    }
}
