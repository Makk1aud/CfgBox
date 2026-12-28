namespace CfgBox.Tests.Infrastructure;

internal static class Assertions
{
    public static void Reject(Action run)
    {
        var error = Record.Exception(run);
        Assert.NotNull(error);
        Assert.True(error is IOException or InvalidDataException or UnauthorizedAccessException,
            $"Unexpected exception: {error}");
    }
}
