namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class DeletionPromptTests
{
    [Theory]
    [InlineData("Deadlock", "mods/example.VPK", "Удалить мод", "Удалить все настройки и моды")]
    [InlineData("Deadlock", "autoexec.cfg", "Удалить конфиг", "Удалить все настройки")]
    [InlineData("Other", "mods/example.vpk", "Удалить конфиг", "Удалить все настройки")]
    public void BulkWarningIncludesModsOnlyForDeadlockPackages(
        string app, string key, string single, string bulk)
    {
        var file = new Config(app, key, key, key, 1);
        var settings = file with { Key = "settings.ini" };
        Assert.Equal(single, DeletionPrompt.Label([file], single: true));
        Assert.Equal(bulk, DeletionPrompt.Label([settings, file], single: false));
    }
}
