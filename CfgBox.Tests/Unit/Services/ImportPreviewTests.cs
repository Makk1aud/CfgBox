using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ImportPreviewTests
{
    const string Zip = @"C:\Demo\export.zip";
    static readonly Config File = new("Editor", "prefs", "Settings", @"C:\Demo\prefs.ini", 15)
        { ArchiveHash = new string('a', 64) };
    static readonly Destination Existing = new(true, 10, DateTime.UnixEpoch);
    readonly Mock<IImportPreview> preview = new(MockBehavior.Strict);

    void SetEntries(params Config[] files)
    {
        var entries = files.Select(f => new ArchiveFormat.Item(f.App, f.Key, f.Size, f.ArchiveHash!)).ToList();
        preview.Setup(p => p.ReadEntries(Zip)).Returns(entries);
        foreach (var f in files)
            preview.Setup(p => p.Resolve(f.App, f.Key)).Returns(f);
    }

    ImportPlan Plan(params Config[] files) => ImportService.CreatePlan(Zip, files, preview.Object);

    [Theory]
    [InlineData(0)]
    [InlineData(ArchiveFormat.CountLimit + 1)]
    public void InvalidCountStopsBeforeOpeningZip(int count)
    {
        Assert.Throws<InvalidDataException>(() => Plan(Enumerable.Repeat(File, count).ToArray()));
        preview.VerifyNoOtherCalls();
    }

    [Fact]
    public void PreviewSeparatesCustomFilesFromReplacementsAndCanOnlyBeginOnce()
    {
        var added = File with { Key = "@file/Editor/Documents/new.ini", Path = @"C:\Demo\new.ini" };
        SetEntries(File, added);
        preview.Setup(p => p.RunningWarning(It.IsAny<IEnumerable<Config>>())).Returns("Running");
        preview.Setup(p => p.Inspect(File.Path)).Returns(Existing);
        preview.Setup(p => p.Inspect(added.Path)).Returns(default(Destination));

        var plan = Plan(File, added);
        Assert.Equal(1, plan.ReplacementCount);
        Assert.Equal(added, Assert.Single(plan.CustomFiles));
        Assert.Equal("Running", plan.RunningWarning);
        plan.Begin();
        Assert.Throws<InvalidDataException>(plan.Begin);
        preview.Verify(p => p.Inspect(File.Path), Times.Exactly(2));
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 11, 0)]
    [InlineData(true, 10, 1)]
    public void ChangedDestinationConsumesApprovalEvenWhenBeginFails(bool exists, long length, int seconds)
    {
        SetEntries(File);
        preview.Setup(p => p.RunningWarning(It.IsAny<IEnumerable<Config>>())).Returns("");
        preview.SetupSequence(p => p.Inspect(File.Path)).Returns(Existing)
            .Returns(new Destination(exists, length, DateTime.UnixEpoch.AddSeconds(seconds)));

        var plan = Plan(File);
        Assert.Throws<IOException>(plan.Begin);
        Assert.Throws<InvalidDataException>(plan.Begin);
    }

    [Fact]
    public void RecheckDetectsFileCreatedDuringStaging()
    {
        preview.SetupSequence(p => p.Inspect(File.Path))
            .Returns(default(Destination)).Returns(default(Destination)).Returns(Existing);
        var plan = new ImportPlan(Zip, [File], "", preview.Object);
        plan.Begin();
        Assert.Throws<IOException>(plan.CheckDestinations);
    }

    [Fact]
    public void ChangedMissingOrRepeatedEntryCannotBeImported()
    {
        SetEntries(File);
        Assert.Throws<InvalidDataException>(() => Plan(File with { ArchiveHash = null }));
        Assert.Throws<InvalidDataException>(() => Plan(File with { ArchiveHash = new string('b', 64) }));
        Assert.Throws<InvalidDataException>(() => Plan(File with { Size = 0 }));
        Assert.Throws<InvalidDataException>(() => Plan(File with { Key = "missing" }));
        Assert.Throws<InvalidDataException>(() => Plan(File, File));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("prefs.ini")]
    [InlineData(@"C:\Other\prefs.ini")]
    public void ResolutionMustMatchFullyQualifiedPreview(string? path)
    {
        SetEntries(File);
        preview.Setup(p => p.Resolve(File.App, File.Key)).Returns(path == null ? null : File with { Path = path });
        Assert.Throws<InvalidDataException>(() => Plan(File));
    }

    [Fact]
    public void DestinationCannotBeZipOrAnotherEntryIgnoringCase()
    {
        var second = File with { Key = "other", Path = File.Path.ToUpperInvariant() };
        SetEntries(File, second);
        Assert.Throws<InvalidDataException>(() => Plan(File, second));
        var self = File with { Path = Zip.ToUpperInvariant() };
        SetEntries(self);
        Assert.Throws<InvalidDataException>(() => Plan(self));
    }
}
