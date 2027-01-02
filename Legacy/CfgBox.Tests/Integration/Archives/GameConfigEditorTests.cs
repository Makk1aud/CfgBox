using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class GameConfigEditorTests
{
    const string Key = "Steam/userdata/123/730/local/cfg/cs2_user_convars_0_slot0.vcfg";
    const string Original = "\"sensitivity\" \"1.200000\"\r\n";

    [Fact]
    public void SavedEditCreatesRestorableBackup()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Key, Original);
        var catalog = temp.Pc("dst");
        var editor = ConfigEditorService.Default.Load(Assert.Single(catalog.Scan()));
        Assert.Single(editor.Settings).Value = "2";
        var backup = editor.Save(temp.Backups);
        Assert.Equal(Original.Replace("1.200000", "2"), temp.Read(Key));
        Archive.Import(backup, Archive.Read(backup, catalog), catalog, temp.Backups);
        Assert.Equal(Original, temp.Read(Key));
    }

    [Fact]
    public void ConcurrentEditCannotBeOverwritten()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Key, Original);
        var editor = ConfigEditorService.Default.Load(Assert.Single(temp.Pc("dst").Scan()));
        Assert.Single(editor.Settings).Value = "2";
        var external = Original.Replace("1.2", "3.2");
        temp.Write("dst", Key, external);
        Assert.Throws<IOException>(() => editor.Save(temp.Backups));
        Assert.Equal(external, temp.Read(Key));
    }

    [Fact]
    public void ApexSettingsKeepBomAndUnrelatedBindings()
    {
        using var temp = new TestFolder();
        const string key = "local/settings.cfg";
        const string original = "\uFEFFmouse_sensitivity \"1.5\"\nbind x \"test\"\n";
        temp.Write("dst", key, original);
        var path = temp.At("dst", key);
        var editor = ConfigEditorService.Default.Load(new Config("Apex Legends", key, "Mouse", path, 0));
        Assert.Single(editor.Settings).Value = "2,5";
        editor.Save(temp.Backups);
        Assert.Equal(original.Replace("1.5", "2.5"), System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path)));
    }
}
