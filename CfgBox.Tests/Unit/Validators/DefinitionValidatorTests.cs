using System.IO;

namespace CfgBox.Tests.Unit.Validators;

[Trait("Category", "Unit")]
public sealed class DefinitionValidatorTests
{
    const string Source = "example.json";
    static readonly ConfigRule Settings = new("settings.ini", "Settings");

    static AppDefinition Example(params ConfigLocation[] locations) =>
        new("Example", ["example"], locations);

    static void AssertRejected(AppDefinition app)
    {
        var error = Assert.Throws<InvalidDataException>(() => DefinitionValidator.Validate(app, Source));
        Assert.Contains(Source, error.Message);
    }

    [Theory]
    [InlineData("Steam", "")]
    [InlineData("Roaming", "")]
    [InlineData("Local", "")]
    [InlineData("Documents", "Saved Games/Example")]
    [InlineData("SteamLibrary", "common/Example")]
    public void AllowsSupportedLocations(string root, string directory)
    {
        var app = Example(new ConfigLocation(root, directory, [Settings]));
        DefinitionValidator.Validate(app, Source);
    }

    [Theory]
    [InlineData("Documents", "")]
    [InlineData("SteamLibrary", "")]
    [InlineData("Unknown", "Example")]
    [InlineData("Local", "../Example")]
    [InlineData("Roaming", "Config/NUL.txt")]
    public void RejectsUnsupportedOrUnsafeLocations(string root, string directory)
    {
        AssertRejected(Example(new ConfigLocation(root, directory, [Settings])));
    }

    [Theory]
    [InlineData("Example/Subfolder")]
    [InlineData("МОИ ФАЙЛЫ")]
    [InlineData("App.")]
    public void RejectsAmbiguousApplicationNames(string name)
    {
        var app = Example(new ConfigLocation("Local", "Example", [Settings]));
        AssertRejected(app with { Name = name });
    }

    [Theory]
    [InlineData("@folder/Example/2/Documents/Settings/file.ini")]
    [InlineData("@file/Example/Documents/file.ini")]
    public void RejectsRulesThatImpersonateUserFiles(string key)
    {
        AssertRejected(Example(new ConfigLocation("Local", "Example", [Settings with { Key = key }])));
    }

    [Theory]
    [InlineData("SETTINGS.ini")]
    [InlineData("Settings.ini.BAK")]
    public void PreventsKeyCollisionsAcrossRootsIncludingCompanions(string duplicate)
    {
        var paired = Settings with { Companion = ".bak", CompanionLabel = "Backup" };
        var first = new ConfigLocation("Local", "Example", [paired]);
        var second = new ConfigLocation("Roaming", "Example", [Settings with { Key = duplicate }]);

        AssertRejected(Example(first, second));
        AssertRejected(Example(second, first));
    }
}
