using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ProcessWindowTests
{
    readonly Mock<IProcessWindows> windows = new(MockBehavior.Strict);

    ProcessActivity Activity(string? prefix, params string[] processes) =>
        new(new() { ["Game"] = new("Game", processes, [], prefix) }, null, windows.Object);

    [Fact]
    public void UnknownApplicationRequiresNoProcessList()
    {
        Assert.Empty(Activity(null, "client").ActivityLabel("Unknown"));
        windows.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutPrefixOnlyProcessPresenceMatters(string? prefix)
    {
        windows.SetupSequence(x => x.Find("client", false)).Returns(new[] { "" }).Returns(Array.Empty<string>());

        var activity = Activity(prefix, "client");
        Assert.Equal("Запущено", activity.ActivityLabel("Game"));
        Assert.Empty(activity.ActivityLabel("Game"));
    }

    [Fact]
    public void MatchingWindowWinsAfterAmbiguousProcessAndStopsLookup()
    {
        windows.Setup(x => x.Find("java", true)).Returns(new[] { "Other" });
        windows.Setup(x => x.Find("javaw", true)).Returns(new[] { "", "gAmE title" });

        var activity = Activity("Game", "java", "javaw", "unused");

        Assert.Equal("Запущено", activity.ActivityLabel("Game"));
        windows.Verify(x => x.Find("unused", true), Times.Never);
    }

    [Fact]
    public void OtherJvmWindowRemainsUncertainEvenWhenNextProcessIsClosed()
    {
        windows.Setup(x => x.Find("java", true)).Returns(new[] { "Other Game" });
        windows.Setup(x => x.Find("javaw", true)).Returns(Array.Empty<string>());
        var activity = Activity("Game", "java", "javaw");

        Assert.Equal("Возможно, запущено", activity.ActivityLabel("Game"));
        Assert.Contains("Возможно, Game сейчас работает.", activity.RunningWarning(
            [new Config("Game", "file", "file", "file", 1)]));
    }

    [Fact]
    public void ExpectedSystemFailuresAreReportedAsUncertain()
    {
        windows.SetupSequence(x => x.Find("client", false))
            .Throws<UnauthorizedAccessException>()
            .Throws<InvalidOperationException>()
            .Throws<System.ComponentModel.Win32Exception>();

        var activity = Activity(null, "client");
        for (var attempt = 0; attempt < 3; attempt++)
            Assert.Equal("Возможно, запущено", activity.ActivityLabel("Game"));
    }
}
