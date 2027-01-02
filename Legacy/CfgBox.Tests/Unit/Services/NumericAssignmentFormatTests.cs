namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class NumericAssignmentFormatTests
{
    readonly NumericAssignmentFormat format = new();
    readonly Dictionary<string, FieldRule> rules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sensitivity"] = new("Sensitivity", 0.01m, 100),
        ["mouse_sensitivity"] = new("Mouse", 0.01m, 100),
        ["volume"] = new("Volume", 0, 1),
        ["setting.defaultres"] = new("Width", 640, 16384, true),
        ["setting.fullscreen"] = new("Fullscreen", 0, 1, true)
    };
    [Fact]
    public void ChangesOnlyEffectiveAssignmentsAndKeepsFormatting()
    {
        const string input = "\uFEFFsensitivity 2\r\n// sensitivity 4\r\n\t\"sensitivity\" \"1.000\" // note\r\nvolume 0.5\r\nbind f \"volume 1\"\r\n";
        var fields = format.Read(input, rules);
        Assert.Equal(2, fields.Count);
        fields[0].Value = "2,25";
        fields[1].Value = "1";
        Assert.Equal(input.Replace("1.000", "2.25").Replace("0.5", "1"), format.Apply(input, fields));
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
        var fields = format.Read(input, rules);
        Assert.Single(fields).Value = value;
        Assert.Throws<InvalidDataException>(() => format.Apply(input, fields));
    }

    [Fact]
    public void VideoSettingsRequireWholeNumbers()
    {
        const string input = "\"setting.defaultres\" \"1920\"\n\"setting.fullscreen\" \"0\"";
        var fields = format.Read(input, rules);
        Assert.True(fields[1].IsSwitch);
        fields[0].Value = "1600.5";
        Assert.Throws<InvalidDataException>(() => format.Apply(input, fields));
    }
}
