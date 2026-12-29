namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class GameConfigTextTests
{
    [Fact]
    public void ChangesOnlyEffectiveAssignmentsAndKeepsFormatting()
    {
        const string input = "\uFEFFsensitivity 2\r\n// sensitivity 4\r\n\t\"sensitivity\" \"1.000\" // note\r\nvolume 0.5\r\nbind f \"volume 1\"\r\n";
        var fields = GameConfigText.Read(input);
        Assert.Equal(2, fields.Count);
        fields[0].Value = "2,25";
        fields[1].Value = "1";
        Assert.Equal(input.Replace("1.000", "2.25").Replace("0.5", "1"), GameConfigText.Apply(input, fields));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1000.1")]
    [InlineData("1; quit")]
    [InlineData("1\nvolume 0")]
    [InlineData("NaN")]
    public void InvalidInputCannotInjectCommands(string value)
    {
        const string input = "mouse_sensitivity \"1\"";
        var fields = GameConfigText.Read(input);
        Assert.Single(fields).Value = value;
        Assert.Throws<InvalidDataException>(() => GameConfigText.Apply(input, fields));
    }

    [Fact]
    public void VideoSettingsRequireWholeNumbers()
    {
        const string input = "\"setting.defaultres\" \"1920\"\n\"setting.fullscreen\" \"0\"";
        var fields = GameConfigText.Read(input);
        Assert.True(fields[1].IsSwitch);
        fields[0].Value = "1600.5";
        Assert.Throws<InvalidDataException>(() => GameConfigText.Apply(input, fields));
    }
}
