using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class CatalogReviewTests
{
    [Fact]
    public void Search()
    {
        (string App, string Query)[] samples = [
            ("JetBrains Rider", "  RIDer "),
            ("Counter-Strike 2", "counter strike"),
            ("Counter-Strike 2", "КС 2"),
            ("Visual Studio Code", "VS Code"),
            ("PUBG", "Пабг"),
            ("Notepad++", "++"),
            ("OBS Studio", "   ")
        ];
        foreach (var (app, query) in samples)
            Assert.True(Catalog.MatchesSearch(app, query), $"Didn't find {app} via {query}");
        Assert.True(!Catalog.MatchesSearch("PUBG", "кс2"), "Unrelated app matched");
    }

    [Fact]
    public void Transfer()
    {
        using var t = new TestFolder();
        string[] paths = [
            "Roaming/obs-studio/themes/Dark.obt",
            "Roaming/discordcanary/settings.json",
            "Roaming/discordptb/settings.json",
            "Roaming/Code/User/profiles/abc/snippets/global.code-snippets",
            "Roaming/Code - Insiders/User/settings.json",
            "Roaming/.minecraft/config/sodium-options.json",
            "Roaming/Minecraft Bedrock/Users/123/games/com.mojang/minecraftpe/options.txt",
            "Local/Packages/Microsoft.MinecraftUWP_8wekyb3d8bbwe/LocalState/games/com.mojang/minecraftpe/options.txt",
            "Roaming/JetBrains/IdeaIC2024.2/inspection/Default.xml",
            "Roaming/JetBrains/PyCharmCE2024.3/filetypes/Custom.xml",
            "Roaming/Notepad++/functionList/python.xml",
            "Roaming/Sublime Text 3/Packages/User/Custom.tmTheme",
            "Documents/My Games/Rocket League/TAGame/Config/TAGame.ini",
            "Steam/userdata/456/570/local/cfg/machine_convars.vcfg",
            "Steam/userdata/456/1422450/remote/user_keys.vcfg"
        ];
        foreach (var path in paths) t.Write("src", path, path);
        t.Write("src", "Roaming/Code/User/profiles/abc/globalStorage/state.vscdb", "excluded");
        t.Write("src", "Roaming/discordptb/Local Storage/private.log", "excluded");
        t.Write("src", "Roaming/obs-studio/plugin_config/obs-websocket/config.json", "excluded");
        t.Export();
        Directory.CreateDirectory(t.At("dst", "Steam/userdata/456"));
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Count == paths.Length, $"Unexpected scan count {files.Count}");
        Archive.Import(t.Zip, files, dst, t.Backups);
        foreach (var path in paths) Assert.True(t.Read(path) == path, $"Missing {path}");
    }
}
