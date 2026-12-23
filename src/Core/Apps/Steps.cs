namespace ABox.AppHost;

internal static class Steps
{
    public static Exception? RunAll(params ReadOnlySpan<Action> steps)
    {
        Exception? first = null;
        foreach(Action step in steps)
        {
            try
            {
                step();
            }
            catch(Exception e)
            {
                first ??= e;
            }
        }
        return first;
    }
}
