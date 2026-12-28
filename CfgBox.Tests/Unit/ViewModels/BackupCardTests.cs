namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class BackupCardTests
{
    static BackupInfo Backup() => new(Path.Combine("private", "backup.zip"), DateTime.UnixEpoch, 1024,
    [
        new("Editor", "prefs", "Preferences", "", 256),
        new("Game", "binds", "Bindings", "", 1024),
        new("Editor", "theme", "Theme", "", 128)
    ], null);

    static BackupCardViewModel Card(BackupInfo backup, bool expanded = false) =>
        new(backup, expanded, new(() => { }), new(() => { }));

    [Fact]
    public void GroupsEntriesByFirstAppearanceAndDisplaysArchiveSize()
    {
        var card = Card(Backup());
        Assert.True(card.MultipleApps);
        Assert.False(card.HasError);
        Assert.Equal("Editor, Game", card.Heading);
        Assert.StartsWith(card.Heading, card.SummaryName);
        Assert.EndsWith("3 файла   ·   1 КБ", card.Metadata);
        Assert.Collection(card.Groups,
            editor =>
            {
                Assert.Equal("Editor", editor.Name);
                Assert.Equal(["prefs", "theme"], editor.Files.Select(row => row.Key));
            },
            game => Assert.Equal(new BackupCardViewModel.FileRow("Bindings", "binds", "1 КБ"),
                Assert.Single(game.Files)));
    }

    [Fact]
    public void DamagedBackupShowsFilenameAndErrorWithoutMisleadingFileCount()
    {
        var card = Card(Backup() with { Files = [], Error = "Invalid ZIP" });
        Assert.True(card.HasError);
        Assert.False(card.MultipleApps);
        Assert.Empty(card.Groups);
        Assert.Equal("backup.zip\nInvalid ZIP", card.Error);
        Assert.Contains("Не удалось", card.Heading);
        Assert.DoesNotContain("файл", card.Metadata);
    }

    [Fact]
    public async Task ToggleNotifiesAccessibleNameAndHintWhenCollapsingRestoredCard()
    {
        var card = Card(Backup(), expanded: true);
        var changed = new List<string?>();
        card.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.StartsWith("Свернуть", card.ToggleName);

        await card.Toggle.ExecuteAsync(null);

        Assert.False(card.IsExpanded);
        Assert.StartsWith("Показать содержимое", card.ToggleName);
        Assert.Contains(nameof(card.IsExpanded), changed);
        Assert.Contains(nameof(card.ToggleHint), changed);
        Assert.Contains(nameof(card.ToggleName), changed);
    }

    [Fact]
    public void DeleteMessageIdentifiesArchiveWithoutRepeatingAppsOrShowingDirectory()
    {
        var message = HistoryViewModel.DeleteMessage(Backup());
        Assert.StartsWith("Editor, Game\n", message);
        Assert.Contains("backup.zip", message);
        Assert.DoesNotContain("private", message);
        Assert.Contains("останутся на месте", message);
    }

    [Fact]
    public async Task HistoryRejectsReentrantLoadAndReturnsToIdleAfterStorageFailure()
    {
        var failure = new IOException("Storage unavailable");
        var errors = new List<Exception>();
        var history = new HistoryViewModel(_ => Task.CompletedTask, _ => false, errors.Add,
            () => throw new InvalidOperationException(), () => throw failure);
        Task<bool>? nested = null;
        history.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(history.IsBusy) && history.IsBusy)
                nested = history.LoadAsync();
        };

        Assert.False(await history.LoadAsync());
        Assert.NotNull(nested);
        Assert.False(await nested);
        Assert.Same(failure, Assert.Single(errors));
        Assert.False(history.IsBusy);
        Assert.Empty(history.Cards);
        Assert.Equal("0 копий   ·   0 Б", history.CountText);
    }
}
