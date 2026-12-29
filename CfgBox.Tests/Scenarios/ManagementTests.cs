using CfgBox.Tests.Infrastructure;
using Moq;

namespace CfgBox.Tests.Scenarios;

[Trait("Category", "Scenarios")]
public sealed class ManagementTests
{
    const string Apex = "Apex Legends";
    const string Cs = "Counter-Strike 2";

    [Fact]
    public async Task ExportEditorReturnsToSameSelectionAndQuery()
    {
        using var folder = new TestFolder();
        folder.Write("src", "Saved Games/Respawn/Apex/local/videoconfig.txt", "test");
        var ui = new Mock<IUserInteraction>(MockBehavior.Strict);
        ui.Setup(x => x.EditConfig(Apex, It.Is<List<Config>>(f => f.Count == 1))).Returns(true);
        var model = new MainViewModel(ui.Object, () => folder.Pc("src"), (_, _) => Task.CompletedTask);
        await model.Scan.ExecuteAsync(null);
        Assert.True(model.HasEditor(Apex));
        Assert.True(model.HasEditor(Cs));
        Assert.False(model.HasEditor("OBS Studio"));
        model.Query = "апекс";
        await model.Files.ToggleAll.ExecuteAsync(null);
        await model.EditFromExport.ExecuteAsync("OBS Studio");
        await model.EditFromExport.ExecuteAsync(Apex);
        Assert.True(model.IsExport);
        Assert.Equal("апекс", model.Query);
        Assert.Equal(Apex, Assert.Single(model.Files.Selected).App);
        ui.VerifyAll();
    }

    [Fact]
    public async Task ManagementOrdersDetectedGamesFirstAndSearchIncludesMissingGames()
    {
        using var folder = new TestFolder();
        folder.Write("src", "Steam/userdata/123/730/local/cfg/cs2_video.txt", "test");
        var ui = new Mock<IUserInteraction>(MockBehavior.Strict);
        ui.Setup(x => x.EditConfig(Cs, It.Is<List<Config>>(files => files.Count == 1))).Returns(false);
        var model = new MainViewModel(ui.Object, () => folder.Pc("src"), (_, _) => Task.CompletedTask);

        await model.Scan.ExecuteAsync(null);
        await model.Files.ToggleAll.ExecuteAsync(null);
        Assert.Single(model.Files.Selected);
        await model.Manage.ExecuteAsync(null);
        Assert.True(model.IsManagement);
        Assert.False(model.Transfer.CanExecute(null));
        var entries = model.VisibleItems.OfType<DirectoryEntry>().ToArray();
        Assert.Equal([Cs, Apex], entries.Select(e => e.Name));
        Assert.True(entries[0].Found);
        Assert.False(entries[1].Found);
        await model.OpenEntry.ExecuteAsync(entries[0]);
        ui.VerifyAll();

        model.Query = "апекс";
        Assert.Equal(Apex, Assert.Single(model.VisibleItems.OfType<DirectoryEntry>()).Name);
        await model.Scan.ExecuteAsync(null);
        Assert.Empty(model.Query);
        Assert.Single(model.Files.Selected);
        Assert.DoesNotContain(model.VisibleItems.OfType<DirectoryEntry>(), row => row.Name == Cs);
        model.Query = "апекс";
        var missing = Assert.Single(model.VisibleItems.OfType<DirectoryEntry>());
        Assert.False(missing.Editor);
        Assert.False(model.Files.CanToggle);
        ui.Setup(x => x.PickFiles(Apex)).Returns([]);
        await model.OpenEntry.ExecuteAsync(missing);
        ui.Verify(x => x.PickFiles(Apex), Times.Once);
    }

    [Fact]
    public async Task EmptyCatalogShowsSupportedAppsButCannotExportThem()
    {
        using var folder = new TestFolder();
        var model = new MainViewModel(Mock.Of<IUserInteraction>(), () => folder.Pc("src"), (_, _) => Task.CompletedTask);
        await model.Scan.ExecuteAsync(null);
        Assert.NotEmpty(model.VisibleItems.OfType<DirectoryEntry>());
        Assert.Empty(model.EmptyText);
        Assert.False(model.Transfer.CanExecute(null));
        model.Query = "кс2";
        Assert.Equal(Cs, Assert.Single(model.VisibleItems.OfType<DirectoryEntry>()).Name);
        model.Query = "nonexistent999";
        Assert.Empty(model.VisibleItems);
        Assert.NotEmpty(model.EmptyText);
    }
}
