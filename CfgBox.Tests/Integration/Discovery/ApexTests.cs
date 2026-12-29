using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class ApexTests
{
    const string Game = "Apex Legends";

    [Fact]
    public void TransferResolvesRedirectedSavedGamesAndSteamAutoexec()
    {
        using var t = new TestFolder();
        string[] keys = ["local/settings.cfg", "local/videoconfig.txt", "profile/profile.cfg"];
        foreach (var key in keys) t.Write("src", "Saved Games/Respawn/Apex/" + key, key);
        t.Write("src", "Saved Games/Respawn/Apex/local/cache.dat", "skip");
        const string cfg = "Steam/steamapps/common/Apex Legends/cfg/";
        t.Write("src", cfg + "autoexec.cfg", "autoexec");
        Directory.CreateDirectory(t.At("dst", cfg));

        var files = t.Pc("src").Scan();
        Assert.Equal(4, files.Count);
        Assert.All(files, file => Assert.Equal(Game, file.App));
        Archive.Export(t.Zip, files);
        var target = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), app => app == Game,
            savedGames: t.At("dst", "Redirected"));
        var incoming = Archive.Read(t.Zip, target);
        Assert.Contains(Game, target.RunningWarning(incoming));
        Archive.Import(t.Zip, incoming, target, t.Backups);

        foreach (var key in keys) Assert.Equal(key, t.Read("Redirected/Respawn/Apex/" + key));
        Assert.Equal("autoexec", t.Read(cfg + "autoexec.cfg"));
    }

    [Theory]
    [InlineData("апекс")]
    [InlineData("Apex")]
    public void SearchByAlias(string query) => Assert.True(Catalog.MatchesSearch(Game, query));
}
