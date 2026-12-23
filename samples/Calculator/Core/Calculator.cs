namespace Calculator.Core;

public sealed class Calculator
{
    private readonly object gate = new();
    private readonly List<double> history = [];

    public IReadOnlyList<double> History
    {
        get
        {
            lock(gate)
            {
                return [.. history];
            }
        }
    }

    public double Add(double a, double b)
    {
        return Keep(a + b);
    }

    public double Subtract(double a, double b)
    {
        return Keep(a - b);
    }

    public double Divide(double a, double b)
    {
        return b == 0 ? throw new DivideByZeroException("Division by zero.") : Keep(a / b);
    }

    private double Keep(double result)
    {
        lock(gate)
        {
            history.Add(result);
        }
        return result;
    }
}
