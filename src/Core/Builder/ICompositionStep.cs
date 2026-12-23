namespace ABox.AppHost;

public interface ICompositionStep
{
    void Apply(AppComposition composition);
}
