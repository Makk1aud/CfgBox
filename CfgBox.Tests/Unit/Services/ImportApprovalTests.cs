namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ImportApprovalTests
{
    // Rejected previews must stop before consulting the on-disk index.
    static CustomPaths Paths() => new([], null, null, null!, []);

    [Theory]
    [InlineData("@file/Editor/Documents/prefs.ini", "prefs.ini", null)]
    [InlineData("@file/Editor/Documents/prefs.ini", "", "digest")]
    [InlineData("@file/Other/Documents/prefs.ini", "prefs.ini", "digest")]
    [InlineData("@folder/Editor/2/Documents/Prefs", "prefs.ini", "digest")]
    public void InvalidCustomPreviewCannotBeConfirmed(string key, string path, string? digest)
    {
        var file = new Config("Editor", key, "Preferences", path, 12) { ArchiveHash = digest };
        var error = Assert.Throws<InvalidDataException>(() =>
            new ImportApproval([file], new([], [], []), Paths()));
        Assert.Contains(key, error.Message);
    }

    [Fact]
    public void UnrecognizedBuiltInEntryCannotSupplyItsOwnDestination()
    {
        var file = new Config("Unknown", "prefs.ini", "Preferences", "prefs.ini", 12);
        var approval = new ImportApproval([file], new([], [], []), Paths());

        Assert.Null(approval.Resolve(file));
        Assert.Null(approval.Resolve(file with { Path = "other.ini" }));
    }

    [Theory]
    [InlineData(@"C:\Users\Demo\Documents\Editor\prefs.ini", "Documents/Editor/prefs.ini")]
    [InlineData(@"C:\Users\Demo\DocumentsOld\prefs.ini", "Profile/DocumentsOld/prefs.ini")]
    [InlineData(@"D:\Games\Editor\prefs.ini", "Library/Editor/prefs.ini")]
    [InlineData(@"E:\Other\prefs.ini", "Disk/E/Other/prefs.ini")]
    public void PortableKeyUsesMostSpecificMatchingRoot(string path, string expected)
    {
        var roots = new Dictionary<string, string> { ["Documents"] = @"C:\Users\Demo\Documents" };
        var paths = new CustomPaths(roots, @"C:\Users\Demo", null, null!, [@"D:\Games"]);

        Assert.Equal(expected, paths.KeyFor(path));
    }
}
