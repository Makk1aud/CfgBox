using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class BuiltInDiscoveryTests
{
    const string Root = @"C:\Demo\User";
    readonly Mock<IDiscoveryFiles> disk = new(MockBehavior.Strict);

    BuiltInDiscovery Discovery(params ConfigRule[] rules)
    {
        var app = new AppDefinition("Editor", [], [new("Local", "User", rules)]);
        return new([app], new() { ["Local"] = @"C:\Demo" }, [], disk.Object);
    }

    void AllowFiles()
    {
        disk.Setup(d => d.PlainPath(It.IsAny<string>())).Returns(true);
        disk.Setup(d => d.DirectoryExists(It.IsAny<string>())).Returns(false);
    }

    [Theory]
    [InlineData("../prefs.ini")]
    [InlineData("CON/prefs.ini")]
    [InlineData("abc/prefs.ini")]
    [InlineData("123/other.ini")]
    [InlineData("123/sub/prefs.ini")]
    [InlineData("")]
    public void InvalidArchiveKeysNeverReachDisk(string key)
    {
        var discovery = Discovery(new ConfigRule("{account}/prefs.ini", "Account"));
        Assert.Null(discovery.Resolve("Editor", key));
        disk.VerifyNoOtherCalls();
    }

    [Fact]
    public void MissingAccountCannotBeCreatedByImport()
    {
        AllowFiles();
        var discovery = Discovery(new ConfigRule("{account}/prefs.ini", "Profile {account}"));
        Assert.Null(discovery.Resolve("Editor", "123/prefs.ini"));
        disk.Setup(d => d.DirectoryExists(Root + @"\123")).Returns(true);
        var file = discovery.Resolve("Editor", "123/prefs.ini");
        Assert.NotNull(file);
        Assert.Equal("Profile 123 · prefs.ini", file.Label);
        Assert.Equal(Root + @"\123\prefs.ini", file.Path);
    }

    [Fact]
    public void ScanSkipsUnavailableAndDuplicateProfiles()
    {
        AllowFiles();
        disk.Setup(d => d.Children(Root, true)).Returns(["A", "B", "b", "C", ".."]);
        disk.Setup(d => d.Length(Root + @"\A\settings.ini")).Throws<UnauthorizedAccessException>();
        disk.Setup(d => d.Length(Root + @"\B\settings.ini")).Returns(42L);
        disk.Setup(d => d.Length(Root + @"\C\settings.ini")).Returns((long?)null);

        var discovery = Discovery(new ConfigRule("{profile}/settings.ini", "Profile {profile}"));
        var result = Assert.Single(discovery.Scan());
        Assert.Equal("B/settings.ini", result.Key);
        Assert.Equal(42, result.Size);
        disk.Verify(d => d.Length(It.IsAny<string>()), Times.Exactly(3));
    }

    [Fact]
    public void NestedModScanRejectsNonPackagesAndUnsafeFolders()
    {
        AllowFiles();
        const string mods = Root + @"\mods";
        disk.Setup(d => d.Children(mods, false)).Returns(["readme.txt"]);
        disk.Setup(d => d.Children(mods, true)).Returns(["..", "maps"]);
        disk.Setup(d => d.Children(mods + @"\maps", false)).Returns(["arena.VPK"]);
        disk.Setup(d => d.Children(mods + @"\maps", true)).Returns([]);
        disk.Setup(d => d.Length(mods + @"\maps\arena.VPK")).Returns(100L);
        var discovery = Discovery(new ConfigRule("mods/{mods}", "Map"));

        var result = Assert.Single(discovery.Scan());
        Assert.Equal("mods/maps/arena.VPK", result.Key);
        Assert.Equal("Map · maps/arena.VPK", result.Label);
        Assert.Null(discovery.Resolve("Editor", "mods/maps/script.exe"));
    }

    [Fact]
    public void CompanionOnlyAppearsInDeletionPreviewAndUnsafeCompanionBlocksDeletion()
    {
        AllowFiles();
        const string companion = Root + @"\prefs.ini.bak";
        disk.Setup(d => d.Length(Root + @"\prefs.ini")).Returns(5L);
        disk.Setup(d => d.Length(companion)).Returns(10L);
        var discovery = Discovery(new ConfigRule("prefs.ini", "Prefs", ".bak", "Backup"));

        var file = Assert.Single(discovery.Scan());
        var deletion = discovery.DeletionFiles([file]);
        Assert.Equal(2, deletion.Count);
        Assert.Equal(companion, deletion[1].Path);
        Assert.Equal(10, deletion[1].Size);

        disk.Setup(d => d.PlainPath(companion)).Returns(false);
        Assert.Throws<IOException>(() => discovery.DeletionFiles([file]));
    }

    [Fact]
    public void MissingSteamLibraryOmitsRuleWithoutProbingOtherRoots()
    {
        var app = new AppDefinition("Game", [], [new("SteamLibrary", "game", [new("settings.ini", "Game")])]);
        disk.Setup(d => d.LibraryDirectory(It.IsAny<string[]>(), "game")).Returns((string?)null);
        var discovery = new BuiltInDiscovery([app], [], [], disk.Object);
        Assert.Empty(discovery.Scan());
        Assert.Null(discovery.Resolve("Game", "settings.ini"));
    }
}
