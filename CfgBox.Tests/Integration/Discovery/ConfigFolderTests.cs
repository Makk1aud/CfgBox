using CfgBox.Tests.Infrastructure;
using Moq;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class ConfigFolderTests
{
    [Fact]
    public async Task ApplicationOpensObsRootAndFileRevealsExactScene()
    {
        using var folder = new TestFolder();
        folder.Write("src", TestFolder.Scene, "scene");
        var ui = new Mock<IUserInteraction>(MockBehavior.Strict);
        var root = folder.At("src", "Roaming/obs-studio");
        var path = folder.At("src", TestFolder.Scene);
        ui.Setup(x => x.Reveal(root));
        ui.Setup(x => x.Reveal(path));
        var model = new MainViewModel(ui.Object, () => folder.Pc("src"), (_, _) => Task.CompletedTask);
        await model.Scan.ExecuteAsync(null);
        var file = Assert.Single(Assert.Single(model.Files.Groups).Rows).File;
        await model.RevealFolder.ExecuteAsync(new[] { file });
        ui.Verify(x => x.Reveal(root), Times.Once);
        await model.Reveal.ExecuteAsync(file);
        ui.Verify(x => x.Reveal(path), Times.Once);
    }

    [Fact]
    public void ImportUsesLocalApexRootInsteadOfSourceOrLocalSubfolder()
    {
        using var folder = new TestFolder();
        folder.Write("src", "Saved Games/Respawn/Apex/local/settings.cfg", "data");
        folder.Export();
        var incoming = Archive.Read(folder.Zip, folder.Pc("dst"));
        Assert.Equal(folder.At("dst", "Saved Games/Respawn/Apex"), ConfigFolders.Primary(incoming));
    }

    [Fact]
    public void SteamUsesAccountConfigFolder()
    {
        using var folder = new TestFolder();
        folder.Write("src", TestFolder.SteamKeys, "binds");
        var files = folder.Pc("src").Scan();
        Assert.Equal(Path.GetDirectoryName(folder.At("src", TestFolder.SteamKeys)), ConfigFolders.Primary(files));
    }
}
