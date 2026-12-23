namespace ABox.AppHost;

internal static class SendFlow
{
    private static readonly AsyncLocal<bool> inside = new();

    public static bool IsInside => inside.Value;

    public static void Enter()
    {
        inside.Value = true;
    }
}
