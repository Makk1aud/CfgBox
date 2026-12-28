namespace CfgBox.Tests.Unit.Validators;

[Trait("Category", "Unit")]
public sealed class CustomKeyTests
{
    [Theory]
    [InlineData("Editor", "@file/Editor/Documents/prefs.ini")]
    [InlineData(Catalog.CustomApp, "Documents/prefs.ini")]
    public void SingleFileRetainsOwnerAndPortableLocation(string app, string expected)
    {
        const string portable = "Documents/prefs.ini";
        var key = CustomKey.File(app, portable);

        Assert.Equal(expected, key);
        Assert.True(CustomKey.Matches(app, key));
        Assert.False(CustomKey.Matches("Other", key));
        Assert.Equal(portable, CustomKey.Label(key));
        Assert.Equal("prefs.ini", CustomKey.Relative(key));
        Assert.Null(CustomKey.Folder(key));
    }

    [Fact]
    public void NestedFolderRetainsBoundaryWhenNamesRepeat()
    {
        var root = CustomKey.Root("Editor", "Profile/Tools/Prefs");
        var key = root + "/Prefs/Theme/main.ini";

        Assert.True(CustomKey.Matches("Editor", key));
        Assert.Equal(root, CustomKey.Folder(key));
        Assert.Equal("Prefs/Theme/main.ini", CustomKey.Relative(key));
        Assert.Equal("Prefs/Prefs/Theme/main.ini", CustomKey.Label(key));
        Assert.Equal("Profile/Tools/Prefs/Prefs/Theme/main.ini", CustomKey.Portable(key));
    }

    [Theory]
    [InlineData("@folder/Editor/2/Documents/Prefs")]
    [InlineData("@folder/Editor/x/Documents/Prefs/prefs.ini")]
    [InlineData("@folder/Editor/1/Documents/Prefs/prefs.ini")]
    [InlineData("@folder/Editor/3/Documents/Prefs/prefs.ini")]
    [InlineData("@file/Editor/Documents")]
    public void RejectsMissingOrAmbiguousFileBoundary(string key)
    {
        Assert.False(CustomKey.Matches("Editor", key));
    }

    [Theory]
    [InlineData("Documents/../prefs.ini")]
    [InlineData("Documents//prefs.ini")]
    [InlineData("Documents/CON.ini")]
    [InlineData("Documents/Lpt².txt")]
    [InlineData("Documents/NUL .cfg")]
    [InlineData("Documents/prefs.ini:stream")]
    [InlineData("Documents/prefs. ")]
    [InlineData("Documents/PROGRA~1/prefs.ini")]
    public void RefusesUnsafePortablePath(string portable)
    {
        Assert.Throws<InvalidDataException>(() => CustomKey.File("Editor", portable));
    }

    [Fact]
    public void LimitsEachComponentAndTheCompleteKeySeparately()
    {
        var segment = new string('a', 255);
        var key = string.Join('/', "a", segment, segment, segment, new string('b', 254));
        Assert.Equal(key, CustomKey.Checked(key));
        Assert.Throws<InvalidDataException>(() => CustomKey.Checked(key + "b"));
        Assert.Throws<InvalidDataException>(() => CustomKey.Checked(segment + "a"));
    }
}
