using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class ReadOnlyEditorTests : IDisposable
{
    const string Key = "Saved Games/Respawn/Apex/local/videoconfig.txt";
    const string Original = "setting.fullscreen 0";
    readonly TestFolder temp = new();
    readonly Config file;

    public ReadOnlyEditorTests()
    {
        temp.Write("dst", Key, Original);
        file = Assert.Single(temp.Pc("dst").Scan());
        new FileInfo(file.Path).IsReadOnly = true;
    }

    public void Dispose()
    {
        if (File.Exists(file.Path)) new FileInfo(file.Path).IsReadOnly = false;
        temp.Dispose();
    }

    ConfigDocument Edited()
    {
        var editor = ConfigEditorService.Default.Load(file);
        Assert.Single(editor.Settings).Value = "1";
        return editor;
    }

    [Fact]
    public void SaveRequiresApprovalAndRestoresProtectionAfterReplacement()
    {
        var editor = Edited();
        Assert.Throws<UnauthorizedAccessException>(() => editor.Save(temp.Backups));
        Assert.False(Directory.Exists(temp.Backups));
        Assert.True(editor.IsReadOnly);
        var backup = editor.Save(temp.Backups, allowReadOnly: true);
        Assert.Equal("setting.fullscreen 1", temp.Read(Key));
        Assert.True(editor.IsReadOnly);
        Assert.Single(Archive.Read(backup, temp.Pc("dst")));
    }

    [Fact]
    public void LockedTargetRemainsProtectedAfterFailure()
    {
        var editor = Edited();
        using (File.OpenRead(file.Path))
            Assert.ThrowsAny<IOException>(() => editor.Save(temp.Backups, allowReadOnly: true));
        Assert.True(editor.IsReadOnly);
        Assert.Equal(Original, temp.Read(Key));
    }

    [Fact]
    public async Task DecliningPromptKeepsEditsAndLeavesFileUntouched()
    {
        var prompts = new List<string>();
        var model = new ConfigEditorViewModel(file.App, [file], () => false,
            (_, warning) => { prompts.Add(warning); return false; });
        await model.SelectFile.ExecuteAsync(file);
        Assert.Single(model.Rows).Enabled = true;
        await model.Save.ExecuteAsync(null);
        Assert.Contains("Только чтение", Assert.Single(prompts));
        Assert.True(model.Dirty);
        Assert.False(model.Saved);
        Assert.True(new FileInfo(file.Path).IsReadOnly);
        Assert.Equal(Original, temp.Read(Key));
    }
}
