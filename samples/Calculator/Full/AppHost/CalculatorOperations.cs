using System.ComponentModel;
using ABox.AppHost;
using ABox.Messages.Contracts;

namespace Calculator.Full;

public sealed class CalculatorOperations: IOperationProvider
{
    public void Describe(OperationSet set)
    {
        set
            .Add("calc/add", "Adds two numbers.", (Core.Calculator calculator, [Description("The first number.")] double a, double b) => calculator.Add(a, b))
            .Add("calc/subtract", "Subtracts b from a.", (Core.Calculator calculator, double a, double b) => calculator.Subtract(a, b))
            .Add("calc/divide", "Divides a by b.", (Core.Calculator calculator, double a, double b) => calculator.Divide(a, b))
            .Add("calc/history", "Shows the results so far.", (Core.Calculator calculator) => calculator.History, Effect.Read);
    }
}
