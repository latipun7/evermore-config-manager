internal static class SmokeRunner
{
    public static int Run(Action suite, TextWriter error)
    {
        try
        {
            suite();
            return 0;
        }
        catch (Exception ex)
        {
            error.WriteLine(ex);
            return 1;
        }
    }
}
