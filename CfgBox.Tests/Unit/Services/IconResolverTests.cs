using Microsoft.Win32;
using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class IconResolverTests
{
    readonly Mock<IIconPlatform<string>> platform = new(MockBehavior.Strict);
    const string Executable = @"C:\Games\Demo.exe";

    string? Resolve(params IconSource[] sources)
    {
        var rules = new IconRules("Software/Apps", "Programs", new() { ["Demo"] = sources });
        return new IconResolver<string>(platform.Object).Load(rules, "Demo");
    }

    void AllowExecutable()
    {
        platform.Setup(x => x.LocalFile(Executable)).Returns(true);
        platform.Setup(x => x.ExtractIcon(Executable)).Returns("image");
    }

    [Theory]
    [InlineData("steam", "../Demo.exe")]
    [InlineData("steam", "bad.exe ")]
    [InlineData("steam", "bad.dll")]
    [InlineData("steam", @"C:\Demo.exe")]
    [InlineData("shortcut", "Demo.lnk")]
    [InlineData("registry", "Demo.exe")]
    [InlineData("store", "Assets")]
    [InlineData("assets", "assets")]
    [InlineData("unknown", "Demo.exe")]
    public void InvalidRulesNeverReachWindows(string kind, string path)
    {
        Assert.Null(Resolve(new IconSource(kind, path)));
        platform.VerifyNoOtherCalls();
    }

    [Fact]
    public void InaccessibleSteamSourceFallsBackToRegistry()
    {
        platform.Setup(x => x.SteamFile("Demo.exe")).Throws<UnauthorizedAccessException>();
        platform.Setup(x => x.RegistryPath(RegistryHive.LocalMachine, "Software/Demo", null)).Returns(@"C:\Games");
        AllowExecutable();

        Assert.Equal("image", Resolve(new("steam", "Demo.exe"), new("registry", "Demo.exe", Key: "Software/Demo")));
    }

    [Fact]
    public void InstalledSourceIgnoresMismatchedUserRegistration()
    {
        platform.Setup(x => x.RegistryPath(RegistryHive.CurrentUser, "Software/Apps/Demo.exe", null)).Returns(@"C:\Wrong.exe");
        platform.Setup(x => x.RegistryPath(RegistryHive.LocalMachine, "Software/Apps/Demo.exe", null)).Returns(Executable);
        AllowExecutable();

        Assert.Equal("image", Resolve(new IconSource("installed", "Demo.exe")));
    }

    [Fact]
    public void ShortcutRequiresExpectedTargetName()
    {
        platform.Setup(x => x.Folder(Environment.SpecialFolder.Programs)).Returns(@"C:\User");
        platform.Setup(x => x.Folder(Environment.SpecialFolder.CommonPrograms)).Returns(@"C:\All");
        platform.Setup(x => x.LocalFile(It.IsAny<string>())).Returns(true);
        platform.Setup(x => x.ShortcutTarget(@"C:\User\Demo.lnk")).Returns(@"C:\Wrong.exe");
        platform.Setup(x => x.ShortcutTarget(@"C:\All\Demo.lnk")).Returns(Executable);
        AllowExecutable();

        Assert.Equal("image", Resolve(new IconSource("shortcut", "Demo.lnk", "demo.exe")));
    }

    [Fact]
    public void VersionedSourceUsesNewestMatchingFolderFirst()
    {
        platform.Setup(x => x.Folder(Environment.SpecialFolder.LocalApplicationData)).Returns(@"C:\User");
        platform.Setup(x => x.Folder(Environment.SpecialFolder.ProgramFiles)).Returns(@"C:\Programs");
        platform.Setup(x => x.LocalDirectory(@"C:\User\Tools")).Returns(true);
        platform.Setup(x => x.Directories(@"C:\User\Tools"))
            .Returns([@"C:\User\Tools\v1", @"C:\User\Tools\zzz", @"C:\User\Tools\v2"]);
        const string latest = @"C:\User\Tools\v2\Demo.exe";
        platform.Setup(x => x.LocalFile(latest)).Returns(true);
        platform.Setup(x => x.ExtractIcon(latest)).Returns("image");

        Assert.Equal("image", Resolve(new IconSource("versioned", "Demo.exe", Key: "Tools", Package: "v")));
    }

    [Fact]
    public void AssetsSkipCorruptIndexAndRejectMalformedHash()
    {
        platform.Setup(x => x.Folder(Environment.SpecialFolder.ApplicationData)).Returns(@"C:\User");
        platform.Setup(x => x.LocalDirectory(It.IsAny<string>())).Returns(true);
        platform.Setup(x => x.RecentIndexes(@"C:\User\Assets\Indexes")).Returns(["broken", "valid"]);
        platform.Setup(x => x.LocalFile(It.IsAny<string>())).Returns(true);
        platform.Setup(x => x.OpenRead("broken")).Returns(new MemoryStream("{"u8.ToArray()));
        const string hash = "0123456789012345678901234567890123456789";
        var json = """{"objects":{"bad.png":{"hash":"../"},"good.png":{"hash":"0123456789012345678901234567890123456789"}}}""";
        platform.Setup(x => x.OpenRead("valid")).Returns(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
        var png = new MemoryStream();
        platform.Setup(x => x.OpenRead(@"C:\User\Assets\Objects\01\" + hash)).Returns(png);
        platform.Setup(x => x.DecodePng(png)).Returns("image");

        var rule = new IconSource("assets", "Assets", Indexes: "Indexes", Objects: "Objects",
            Resources: ["bad.png", "good.png"]);
        Assert.Equal("image", Resolve(rule));
        Assert.False(png.CanRead);
    }

    [Fact]
    public void StoreChecksPublisherAndRejectsOversizedPng()
    {
        platform.Setup(x => x.PackageIds("Software/Store")).Returns(["Demo_1_Other", "Demo_1_Publisher"]);
        platform.Setup(x => x.RegistryPath(RegistryHive.CurrentUser, "Software/Store/Demo_1_Publisher", "Root"))
            .Returns(@"C:\Store");
        platform.Setup(x => x.LocalDirectory(It.IsAny<string>())).Returns(true);
        platform.Setup(x => x.Files(@"C:\Store\Assets", "Logo*.png")).Returns(["large.png"]);
        platform.Setup(x => x.LocalFile("large.png")).Returns(true);
        platform.Setup(x => x.OpenRead("large.png")).Returns(new MemoryStream(new byte[1024 * 1024 + 1]));

        var rule = new IconSource("store", "Assets", Key: "Software/Store", Value: "Root",
            Package: "Demo", Publisher: "Publisher", Resources: ["Logo"]);
        Assert.Null(Resolve(rule));
        platform.Verify(x => x.OpenRead("large.png"), Times.Once);
    }
}
