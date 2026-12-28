namespace CfgBox.Tests.Infrastructure;

internal static class Assertions
{
    public static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    public static void Reject(Action run)
    {
        try { run(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { return; }
        throw new Exception("Operation unexpectedly succeeded");
    }
}
