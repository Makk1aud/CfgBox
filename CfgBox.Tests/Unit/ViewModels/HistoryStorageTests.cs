using Moq;

namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class HistoryStorageTests
{
    readonly Mock<IBackupStore> store = new(MockBehavior.Strict);
    readonly List<Exception> errors = [];
    readonly List<string> opened = [];
    readonly BackupInfo backup = new("settings.zip", DateTime.UnixEpoch, 1024, [], null);

    HistoryViewModel Create(bool confirm = true) => new(path =>
    {
        opened.Add(path);
        return Task.CompletedTask;
    }, _ => confirm, errors.Add, store.Object);

    [Fact]
    public async Task CorruptArchiveAllowsDeletionButNotRestore()
    {
        var broken = backup with { Error = "Invalid ZIP" };
        store.Setup(s => s.List()).Returns([broken]);
        var history = Create(false);
        Assert.True(await history.LoadAsync());
        var card = Assert.Single(history.Cards);

        Assert.False(card.Restore.CanExecute(null));
        Assert.True(card.Delete.CanExecute(null));
        await card.Restore.ExecuteAsync(null);
        await card.Delete.ExecuteAsync(null);

        Assert.Empty(opened);
        Assert.Empty(errors);
        Assert.False(history.IsBusy);
        store.Verify(s => s.Delete(It.IsAny<BackupInfo>()), Times.Never);
    }

    [Fact]
    public async Task DeleteRefreshesCardsBeforeNotificationAndPreservesExpandedBackup()
    {
        var other = backup with { Path = "other.zip" };
        store.SetupSequence(s => s.List()).Returns([backup, other]).Returns([other]);
        store.Setup(s => s.Delete(backup));
        var history = Create();
        Assert.True(await history.LoadAsync());
        await history.Cards[1].Toggle.ExecuteAsync(null);
        var notifications = new List<int>();
        history.Changed += () => notifications.Add(history.Cards.Count);

        await history.Cards[0].Delete.ExecuteAsync(null);

        var remaining = Assert.Single(history.Cards);
        Assert.True(remaining.IsExpanded);
        Assert.Equal(1, Assert.Single(notifications));
        await remaining.Restore.ExecuteAsync(null);
        Assert.Equal(other.Path, Assert.Single(opened));
        store.Verify(s => s.Delete(backup), Times.Once);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedDeleteOrRefreshReportsErrorAndReleasesCommands(bool failDelete)
    {
        var failure = new IOException("Backup unavailable");
        store.SetupSequence(s => s.List()).Returns([backup]).Throws(failure);
        var delete = store.Setup(s => s.Delete(backup));
        if (failDelete) delete.Throws(failure);
        var history = Create();
        Assert.True(await history.LoadAsync());
        var card = Assert.Single(history.Cards);
        var states = new List<bool>();
        card.Delete.CanExecuteChanged += (_, _) => states.Add(card.Delete.CanExecute(null));

        await card.Delete.ExecuteAsync(null);

        Assert.Same(failure, Assert.Single(errors));
        Assert.Equal([false, true], states);
        Assert.False(history.IsBusy);
        store.Verify(s => s.List(), Times.Exactly(failDelete ? 1 : 2));
    }
}
