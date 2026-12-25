using ABox.Composition;
using Calculator.Full;

namespace ABox.AppHost.Tests;

internal static class Roots
{
    public static CompositionRoot Calculator()
    {
        return new CompositionRoot().Detect(typeof(Roots).Assembly);
    }

    public static CompositionRoot Tests()
    {
        return Calculator().Without<CalculatorInstaller>();
    }
}
