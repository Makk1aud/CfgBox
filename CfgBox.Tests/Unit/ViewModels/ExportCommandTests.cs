using Moq;

namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class ExportCommandTests
{
    readonly Mock<IUserInteraction> ui = new(MockBehavior.Strict);
    readonly Mock<Func<Catalog>> catalog = new(MockBehavior.Strict);
    readonly Config file = new("Editor", "prefs", "Preferences", "prefs.ini", 15);

    MainViewModel SelectedModel()
    {
        var model = new MainViewModel(ui.Object, catalog.Object,
            (_, _) => throw new InvalidOperationException("Unexpected icon lookup"),
            () => throw new IOException("Storage unavailable"));
        model.Files.Load(new([file], false, [], new(), [(file.App, file.Key)]), true);
        return model;
    }

    [Fact]
    public async Task CancelledSaveKeepsSelectionAndReturnsToIdle()
    {
        ui.Setup(x => x.SaveZip()).Returns((string?)null);
        var model = SelectedModel();
        var states = new List<bool>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.Ready)) states.Add(model.Ready);
        };

        await model.Transfer.ExecuteAsync(null);

        Assert.Equal([false, true], states);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        Assert.True(model.Transfer.CanExecute(null));
        ui.Verify(x => x.SaveZip(), Times.Once);
        ui.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UnavailableBackupStoragePreservesExportAndReportsFailureOnce()
    {
        ui.Setup(x => x.Ask(It.IsAny<string>(), "Storage unavailable", null, false, null, null)).Returns(false);
        var model = SelectedModel();

        await model.Backups.ExecuteAsync(null);

        Assert.True(model.IsExport);
        Assert.True(model.Ready);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        ui.Verify(x => x.Ask(It.IsAny<string>(), "Storage unavailable", null, false, null, null), Times.Once);
        catalog.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CatalogFailureLeavesCurrentSelectionIntact(bool openingArchive)
    {
        var model = SelectedModel();
        if (openingArchive) ui.Setup(x => x.OpenZip()).Returns("example.zip");
        catalog.Setup(x => x()).Throws(new InvalidDataException("Invalid definitions"));
        ui.Setup(x => x.Ask(It.IsAny<string>(), "Invalid definitions", null, false, null, null)).Returns(false);

        var command = openingArchive ? model.Open : model.Secondary;
        await command.ExecuteAsync(null);

        Assert.True(model.Ready);
        Assert.True(model.IsExport);
        Assert.Null(model.HintPath);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        catalog.Verify(x => x(), Times.Once);
        ui.Verify(x => x.Ask(It.IsAny<string>(), "Invalid definitions", null, false, null, null), Times.Once);
    }

    [Fact]
    public void RepeatingFilterDoesNotRequestAnotherScrollOrClearHiddenSelection()
    {
        var model = SelectedModel();
        var scrolls = new List<string?>();
        model.ScrollRequested += scrolls.Add;

        model.Query = "!";
        model.Query = "!";

        Assert.Null(Assert.Single(scrolls));
        Assert.Empty(model.VisibleItems);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        model.Query = "";
        Assert.Single(model.VisibleItems);
        Assert.Equal(2, scrolls.Count);
    }

    [Fact]
    public async Task CommandsWithStaleRowsCannotModifyFilesBeforeCatalogIsReady()
    {
        var model = SelectedModel();
        var group = Assert.Single(model.Files.Groups);

        await model.RefreshActivity();
        await model.Add.ExecuteAsync(null);
        await model.AddFiles.ExecuteAsync(file.App);
        await model.AddFolder.ExecuteAsync(file.App);
        await model.Choose.ExecuteAsync(file);
        await model.Forget.ExecuteAsync(file);
        await model.ForgetFolder.ExecuteAsync(file);
        await model.Delete.ExecuteAsync(file);
        await model.DeleteAll.ExecuteAsync(group);

        Assert.True(model.Ready);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        ui.VerifyNoOtherCalls();
        catalog.VerifyNoOtherCalls();
    }
}
