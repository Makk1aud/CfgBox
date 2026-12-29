namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class SettingRowTests
{
    [Fact]
    public void SwitchChangesOnlyWhenToggledAndRestoresOriginal()
    {
        var setting = Assert.Single(GameConfigText.Read("setting.fullscreen 1"));
        int edits = 0;
        var row = new SettingRow(setting, () => edits++);

        Assert.True(row.IsSwitch);
        Assert.True(row.Enabled);
        row.Enabled = true;
        Assert.Equal(0, edits);
        row.Enabled = false;
        Assert.True(row.Changed);
        Assert.Equal("0", setting.Value);
        row.Enabled = true;
        Assert.False(row.Changed);
        Assert.Equal(2, edits);
    }

    [Fact]
    public void DecimalValueIsNotASwitchAndCanBeRevertedBeforeSave()
    {
        var setting = Assert.Single(GameConfigText.Read("sensitivity 1.5"));
        var row = new SettingRow(setting, () => { });
        Assert.False(row.IsSwitch);
        row.Value = "2,5";
        Assert.True(row.Changed);
        Assert.Equal("2.5", setting.Validated());
        row.Value = "1.5";
        Assert.False(row.Changed);
    }
}
