internal static class RunnerTests
{
    public static bool Run()
    {
        using var error = new StringWriter();
        try
        {
            var exit = SmokeRunner.Run(Fail, error);
            var report = error.ToString();
            if (exit == 1 && report.Contains("InvalidOperationException: Regression probe") &&
                report.Contains("RunnerTests.Fail")) return true;
            Console.Error.WriteLine($"Expected exit 1 and exception details with stack trace. Got {exit}: {report}");
        }
        catch (InvalidOperationException)
        {
            Console.Error.WriteLine("Regression: assertion escaped the smoke runner.");
        }
        return false;
    }

    private static void Fail() => throw new InvalidOperationException("Regression probe");
}
