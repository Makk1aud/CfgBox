using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class PubgTests
{
    [Fact]
    public void Scan()
    {
        using var t = new TestFolder();
        const string folder = "Local/TslGame/Saved/Config/WindowsNoEditor/";
        string[] names = ["GameUserSettings.ini", "Engine.ini", "Input.ini", "Scalability.ini"];
        foreach (var name in names) t.Write("src", folder + name, name);
        t.Write("src", folder + "Private.ini", "excluded");
        t.Write("src", folder + "Engine.ini.bak", "excluded");
        t.Write("src", folder + "nested/Input.ini", "excluded");

        var files = t.Pc("src").Scan();
        Assert.True(files.Count == names.Length, "Unexpected PUBG file count");
        foreach (var name in names)
        {
            var file = files.Single(f => f.App == "PUBG" && f.Key == name);
            Assert.True(file.Path == t.At("src", folder + name), $"Wrong PUBG path for {name}");
        }

        t.Export();
        var dst = t.Pc("dst");
        var selected = Archive.Read(t.Zip, dst).Single(f => f.Key == "Input.ini");
        Archive.Import(t.Zip, [selected], dst, t.Backups);
        Assert.True(t.Read(folder + "Input.ini") == "Input.ini", "PUBG input settings missing");
        Assert.True(dst.Scan().Single().Key == "Input.ini", "Unselected PUBG files imported");
    }
}
