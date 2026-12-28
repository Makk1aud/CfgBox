using Moq;

namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class MainViewModelTests
{
    readonly Mock<IUserInteraction> ui = new(MockBehavior.Strict);
    readonly Mock<Func<Catalog>> catalog = new(MockBehavior.Strict);

    MainViewModel Create() => new(ui.Object, catalog.Object,
        (_, _) => throw new InvalidOperationException("Unexpected icon lookup"));

    [Fact]
    public async Task CancellingArchivePickerKeepsExportSelectionAndSkipsDiscovery()
    {
        ui.Setup(x => x.OpenZip()).Returns((string?)null);
        var model = Create();
        var file = new Config("Example", "key", "name", "example.ini", 42);
        model.Files.Load(new([file], false, [], new(), []), reset: true);
        model.Files.Groups.Single().Rows.Single().Toggle.Execute(null);

        await model.Open.ExecuteAsync(null);

        Assert.True(model.IsExport);
        Assert.Equal(file, Assert.Single(model.Files.Selected));
        Assert.True(model.Transfer.CanExecute(null));
        ui.Verify(x => x.OpenZip(), Times.Once);
        ui.VerifyNoOtherCalls();
        catalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task OpenIgnoresReentrantScanWhilePickerIsActive()
    {
        var model = Create();
        Task? nestedScan = null;
        ui.Setup(x => x.OpenZip()).Callback(() =>
        {
            Assert.True(model.IsBusy);
            nestedScan = model.Scan.ExecuteAsync(null);
        }).Returns((string?)null);

        await model.Open.ExecuteAsync(null);
        Assert.NotNull(nestedScan);
        await nestedScan;

        Assert.True(model.Ready);
        catalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FailedScanReportsErrorAndAllowsAnotherCommand()
    {
        var model = Create();
        const string message = "Catalog unavailable";
        catalog.Setup(x => x()).Throws(new IOException(message));
        ui.Setup(x => x.Ask(It.IsAny<string>(), message, null, false, null, null)).Returns(false);
        ui.Setup(x => x.OpenZip()).Returns((string?)null);

        await model.Scan.ExecuteAsync(null);
        await model.Open.ExecuteAsync(null);

        ui.Verify(x => x.Ask(It.IsAny<string>(), message, null, false, null, null), Times.Once);
        ui.Verify(x => x.OpenZip(), Times.Once);
        Assert.True(model.Ready);
    }

    [Fact]
    public async Task RevealUsesSelectedDestinationEvenWhenDisplayNameDiffers()
    {
        var model = Create();
        var file = new Config("Example", "key", "name", "example.ini", 42);
        ui.Setup(x => x.Reveal(file.Path));

        await model.Reveal.ExecuteAsync(file);

        ui.Verify(x => x.Reveal(file.Path), Times.Once);
        ui.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("example.ini")]
    public async Task RevealRejectsMissingOrStaleBinding(object? value)
    {
        var model = Create();

        Assert.False(model.Reveal.CanExecute(value));
        await model.Reveal.ExecuteAsync(value);

        ui.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EmptySelectionPreventsExportDialog()
    {
        var model = Create();

        Assert.False(model.Transfer.CanExecute(null));
        await model.Transfer.ExecuteAsync(null);

        ui.VerifyNoOtherCalls();
    }
}
