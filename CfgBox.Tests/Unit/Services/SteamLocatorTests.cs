using Moq;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class SteamLocatorTests
{
    const string Steam = @"C:\Games\Steam";
    const string Index = Steam + @"\apps\libraries.vdf";
    readonly Mock<ISteamEnvironment> environment = new(MockBehavior.Strict);
    readonly SteamLocator locator;

    public SteamLocatorTests()
    {
        environment.SetupGet(x => x.Settings).Returns(new SteamSettings(
            [new("User", "Root"), new("Machine", "Root")], "Steam", "apps/libraries.vdf"));
        locator = new SteamLocator(environment.Object);
    }

    [Fact]
    public void InaccessibleUserKeyDoesNotHideMachineInstallation()
    {
        environment.Setup(x => x.RegistryValue("User", "Root")).Throws<UnauthorizedAccessException>();
        environment.Setup(x => x.RegistryValue("Machine", "Root")).Returns(Steam);
        environment.Setup(x => x.PlainPath(Steam)).Returns(true);
        environment.Setup(x => x.DirectoryExists(Steam)).Returns(true);

        Assert.Equal(Steam, locator.Installation());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("relative")]
    [InlineData(@"C:\Junction")]
    [InlineData(@"D:\Missing")]
    public void UnusableInstallationsFallBackToProgramFiles(string? candidate)
    {
        environment.Setup(x => x.RegistryValue(It.IsAny<string>(), "Root")).Returns(candidate);
        environment.Setup(x => x.PlainPath(@"C:\Junction")).Returns(false);
        environment.Setup(x => x.PlainPath(@"D:\Missing")).Returns(true);
        environment.Setup(x => x.DirectoryExists(@"D:\Missing")).Returns(false);
        environment.SetupGet(x => x.ProgramFiles).Returns(@"C:\Programs");

        Assert.Equal(@"C:\Programs\Steam", locator.Installation());
    }

    [Theory]
    [InlineData("../bad")]
    [InlineData("apps//icon")]
    [InlineData(@"C:\other")]
    public void UnsafeFileRequestsNeverProbeTheMachine(string relative)
    {
        Assert.Null(locator.LocateFile(relative));
        environment.VerifyNoOtherCalls();
    }

    [Fact]
    public void LinkedIndexIsNeverRead()
    {
        environment.Setup(x => x.PlainPath(Index)).Returns(false);

        Assert.Equal([Steam], locator.Libraries(Steam));
        environment.Verify(x => x.ReadLines(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void UnreadableIndexLeavesPrimaryLibraryAvailable()
    {
        environment.Setup(x => x.PlainPath(Index)).Returns(true);
        environment.Setup(x => x.ReadLines(Index)).Throws<IOException>();

        Assert.Equal([Steam], locator.Libraries(Steam));
    }

    [Theory]
    [InlineData(true, @"C:\Games\Steam\apps\icon.exe")]
    [InlineData(false, @"D:\Games\apps\icon.exe")]
    public void FirstSafeFileWinsAndLookupStopsImmediately(bool inPrimary, string expected)
    {
        environment.Setup(x => x.RegistryValue("User", "Root")).Returns(Steam);
        environment.Setup(x => x.PlainPath(It.IsAny<string>())).Returns(true);
        environment.Setup(x => x.DirectoryExists(It.IsAny<string>())).Returns(true);
        environment.Setup(x => x.FileExists(Steam + @"\apps\icon.exe")).Returns(inPrimary);
        environment.Setup(x => x.ReadLines(Index)).Returns(new[]
        {
            "{", "\"label\" \"ignored\"", "\"path\" \"relative\"", "\"path\" \"D:\\\\Games\""
        });
        environment.Setup(x => x.FileExists(@"D:\Games\apps\icon.exe")).Returns(true);

        Assert.Equal(expected, locator.LocateFile("apps/icon.exe"));
        environment.Verify(x => x.ReadLines(Index), inPrimary ? Times.Never() : Times.Once());
    }

    [Fact]
    public void CandidateBehindJunctionIsNeverProbed()
    {
        environment.Setup(x => x.RegistryValue("User", "Root")).Returns(Steam);
        environment.Setup(x => x.PlainPath(Steam)).Returns(true);
        environment.Setup(x => x.DirectoryExists(Steam)).Returns(true);
        environment.Setup(x => x.PlainPath(Steam + @"\apps\icon.exe")).Returns(false);
        environment.Setup(x => x.PlainPath(Index)).Returns(false);

        Assert.Null(locator.LocateFile("apps/icon.exe"));
        environment.Verify(x => x.FileExists(It.IsAny<string>()), Times.Never);
    }
}
