namespace CfgBox.Tests.Unit.Validators;

[Trait("Category", "Unit")]
public sealed class FilePatternTests
{
    [Theory]
    [InlineData("profiles/{profile}/{name}.ini", true)]
    [InlineData("userdata/{account}/slot{number}.cfg", true)]
    [InlineData("Tools/Editor{version}/settings.xml", true)]
    [InlineData("custom/{mods}", true)]
    [InlineData("{mods}", false)]
    [InlineData("{profile}/{mods}", false)]
    [InlineData("{version}/settings.xml", false)]
    [InlineData("profiles/{name}", false)]
    [InlineData("configs/{unknown}.ini", false)]
    public void RestrictsPlaceholdersToSupportedPositions(string key, bool expected)
    {
        Assert.Equal(expected, FilePattern.Valid(new ConfigRule(key, "Config")));
    }

    [Theory]
    [InlineData("settings.ini", ".bak", "Backup", true)]
    [InlineData("settings.ini", ".bak", " ", false)]
    [InlineData("settings.ini", "bak", "Backup", false)]
    [InlineData("settings.ini", ".bak/config.ini", "Backup", false)]
    [InlineData("mods/{mods}", ".bak", "Backup", false)]
    public void ValidatesCompanionSuffixAndLabel(string key, string suffix, string label, bool expected)
    {
        Assert.Equal(expected, FilePattern.Valid(new ConfigRule(key, "Config", suffix, label)));
    }

    [Theory]
    [InlineData("4294967295", true)]
    [InlineData("4294967296", false)]
    [InlineData("+42", false)]
    [InlineData("１２", false)]
    public void AccountFolderRequiresUnsignedAsciiId(string folder, bool expected)
    {
        var pattern = new FilePattern("{account}/settings.cfg");
        Assert.Equal(expected, pattern.Matches(0, folder));
    }

    [Theory]
    [InlineData("Editor2026.1.0", true)]
    [InlineData("Editor2026", false)]
    [InlineData("Editor2026.2preview", false)]
    [InlineData("Other2026.1", false)]
    public void VersionFolderRequiresMatchingProductAndNumericRelease(string folder, bool expected)
    {
        var pattern = new FilePattern("Editor{version}/settings.xml");
        Assert.Equal(expected, pattern.Matches(0, folder));
    }
}
