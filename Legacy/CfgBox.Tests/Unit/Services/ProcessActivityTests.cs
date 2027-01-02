using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ProcessActivityTests
{
    static Config FileFor(string app, string key) => new(app, key, key, key, 1);

    [Fact]
    public void LabelReflectsProcessStartingAndClosingBetweenRefreshes()
    {
        var running = new Mock<Func<string, bool>>(MockBehavior.Strict);
        running.SetupSequence(check => check("Editor")).Returns(false).Returns(true).Returns(false);
        var activity = new ProcessActivity([], running.Object);

        Assert.Empty(activity.ActivityLabel("Editor"));
        Assert.Equal("Запущено", activity.ActivityLabel("Editor"));
        Assert.Empty(activity.ActivityLabel("Editor"));
    }

    [Fact]
    public void EmptySelectionSkipsProcessChecks()
    {
        var running = new Mock<Func<string, bool>>(MockBehavior.Strict);
        var activity = new ProcessActivity([], running.Object);

        Assert.Empty(activity.RunningWarning([]));
        running.VerifyNoOtherCalls();
    }

    [Fact]
    public void ClosedApplicationsDoNotTriggerWarning()
    {
        var activity = new ProcessActivity([], _ => false);

        Assert.Empty(activity.RunningWarning([FileFor("Editor", "prefs")]));
    }

    [Fact]
    public void WarningChecksEachApplicationOnceAndListsOnlyActiveOnes()
    {
        var running = new Mock<Func<string, bool>>(MockBehavior.Strict);
        running.Setup(check => check("Editor")).Returns(true);
        running.Setup(check => check("Game")).Returns(false);
        running.Setup(check => check("Player")).Returns(true);
        var activity = new ProcessActivity([], running.Object);

        var warning = activity.RunningWarning([
            FileFor("Editor", "prefs"),
            FileFor("Game", "binds"),
            FileFor("Player", "audio"),
            FileFor("Editor", "theme")
        ]);

        Assert.Contains("Editor", warning);
        Assert.Contains("Player", warning);
        Assert.DoesNotContain("Game", warning);
        running.Verify(check => check("Editor"), Times.Once);
        running.Verify(check => check("Game"), Times.Once);
        running.Verify(check => check("Player"), Times.Once);
    }
}
