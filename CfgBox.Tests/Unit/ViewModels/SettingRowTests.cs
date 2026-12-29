namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class SettingRowTests
{
    [Theory]
    [InlineData(0, "Рекомендуется — выключено")]
    [InlineData(1, "Рекомендуется — включено")]
    public void RecommendationDoesNotChangeWhenSwitchIsToggled(int target, string hint)
    {
        var rule = new FieldRule("Тени", 0, 1, true, Recommended: target);
        var row = new SettingRow(new ConfigField("shadow", "0", 0, rule), () => { });
        Assert.Equal(hint, row.Hint);
        row.Enabled = true;
        Assert.Equal(hint, row.Hint);
        Assert.Equal("Включено", row.SwitchState);
    }

    [Fact]
    public void SwitchChangesOnlyWhenToggledAndRestoresOriginal()
    {
        var setting = new ConfigField("setting.fullscreen", "1", 0, new FieldRule("Fullscreen", 0, 1, true));
        int edits = 0;
        var row = new SettingRow(setting, () => edits++);

        Assert.True(row.IsSwitch);
        Assert.True(row.Enabled);
        Assert.Equal("Включено", row.SwitchState);
        row.Enabled = true;
        Assert.Equal(0, edits);
        row.Enabled = false;
        Assert.True(row.Changed);
        Assert.Equal("0", setting.Value);
        Assert.Equal("Выключено", row.SwitchState);
        Assert.Equal("Включено", row.OriginalDisplay);
        row.Enabled = true;
        Assert.False(row.Changed);
        Assert.Equal(2, edits);
    }

    [Fact]
    public void DecimalValueIsNotASwitchAndCanBeRevertedBeforeSave()
    {
        var setting = new ConfigField("sensitivity", "1.5", 0, new FieldRule("Sensitivity", 0.01m, 100));
        var row = new SettingRow(setting, () => { });
        Assert.False(row.IsSwitch);
        row.Value = "2,5";
        Assert.True(row.Changed);
        Assert.Equal("2.5", setting.Validated());
        Assert.Equal("1.5", row.OriginalDisplay);
        row.Value = "1.5";
        Assert.False(row.Changed);
    }

    [Theory]
    [InlineData("1.000", "Высокое")]
    [InlineData("3.500", "Значение из файла")]
    public void ChoicesPreserveOriginalTextWhenReverted(string initial, string description)
    {
        var rule = new FieldRule("Качество", 1, 2,
            Options: new() { [1] = "Высокое", [1.75m] = "Среднее", [2] = "Низкое" }, Recommended: 2);
        var setting = new ConfigField("quality", initial, 0, rule);
        var row = new SettingRow(setting, () => { });
        var original = row.SelectedOption;
        Assert.NotNull(original);
        Assert.Equal(description, original.Label);
        Assert.False(row.Changed);

        row.SelectedOption = row.Options.Single(o => o.Label == "Среднее");
        Assert.Equal("1.75", setting.Validated());
        Assert.Equal("2", Assert.Single(row.Options, o => o.Recommended).Value);
        Assert.True(row.Optimize());
        Assert.Equal($"{description} · {initial}", row.OriginalDisplay);
        Assert.Equal("Низкое", row.SelectedOption?.Label);
        row.SelectedOption = original;
        Assert.Equal(initial, setting.Value);
        Assert.False(row.Changed);
    }
}
