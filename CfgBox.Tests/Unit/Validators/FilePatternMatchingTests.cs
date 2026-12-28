namespace CfgBox.Tests.Unit.Validators;

[Trait("Category", "Unit")]
public sealed class FilePatternMatchingTests
{
    [Theory]
    [InlineData("slot[2].CFG", true)]
    [InlineData("slot[２０].cfg", false)]
    [InlineData("slot[2]xcfg", false)]
    [InlineData("slot[2].cfg.bak", false)]
    [InlineData("other-slot[2].cfg", false)]
    public void NumberTokenEscapesLiteralDelimitersAndMatchesEntireLeaf(string leaf, bool expected)
    {
        var pattern = new FilePattern("profiles/{profile}/slot[{number}].cfg");
        Assert.True(pattern.Matches(0, "profiles"));
        Assert.False(pattern.Matches(0, "other"));
        Assert.True(pattern.Matches(1, "Игрок 1"));
        Assert.Equal(expected, pattern.Matches(2, leaf));
    }

    [Theory]
    [InlineData("мой профиль.ini", true)]
    [InlineData(".ini", false)]
    [InlineData("nested/prefs.ini", false)]
    public void NameTokenRequiresOneNonemptyLeaf(string leaf, bool expected)
    {
        Assert.Equal(expected, new FilePattern("{name}.ini").Matches(0, leaf));
    }

    [Fact]
    public void OnlyModTreesAllowExtraLevels()
    {
        var mods = new FilePattern("addons/{mods}");
        var config = new FilePattern("addons/prefs.ini");

        Assert.False(mods.AcceptsLength(1));
        Assert.True(mods.AcceptsLength(2));
        Assert.True(mods.AcceptsLength(3));
        Assert.True(config.AcceptsLength(2));
        Assert.False(config.AcceptsLength(3));
        Assert.True(FilePattern.IsMod("addon.VPK"));
        Assert.False(FilePattern.IsMod("addon.vpk.bak"));
    }
}
