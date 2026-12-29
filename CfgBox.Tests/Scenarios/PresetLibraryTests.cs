using CfgBox.Tests.Infrastructure;
using Moq;

namespace CfgBox.Tests.Scenarios;

[Trait("Category", "Scenarios")]
public sealed class PresetLibraryTests
{
    const string Video = "Saved Games/Respawn/Apex/local/videoconfig.txt";
    const string Original = "setting.shadow_enable 1\nsetting.mat_forceaniso 2\nsetting.stream_memory 500\n";

    [Fact]
    public async Task BundledLibraryPreviewsWithoutWritingAndRetainsExportSelection()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Video, Original);
        var model = new MainViewModel(new Mock<IUserInteraction>(MockBehavior.Strict).Object,
            () => temp.Pc("dst"), (_, _) => Task.CompletedTask);
        await model.Scan.ExecuteAsync(null);
        await model.Files.ToggleAll.ExecuteAsync(null);
        await model.Presets.ExecuteAsync(null);
        Assert.True(model.IsPresets);
        Assert.False(model.Transfer.CanExecute(null));
        var library = model.Library;
        Assert.Equal(2, library.Apps.Count);
        Assert.Equal("Apex Legends", library.Selected!.Name);
        var cards = library.Selected.Cards;
        Assert.Equal(2, cards.Count);
        var previews = new List<PresetCard>();
        library.PreviewRequested += previews.Add;
        foreach (var card in cards)
        {
            await library.Preview.ExecuteAsync(card);
            var editor = new ConfigEditorViewModel(card.Preset.App, card.Files, () => false,
                (_, _) => false, preset: card.Preset);
            await editor.SelectFile.ExecuteAsync(Assert.Single(card.Files));
            Assert.True(editor.Dirty, editor.Message);
            var filter = editor.Rows.Single(row => row.Key == "setting.mat_forceaniso");
            Assert.Equal(card.Preset.UseRecommended ? "1" : "8", filter.Value);
            Assert.Equal(Original, temp.Read(Video));
            Assert.False(editor.CanClose());
        }
        library.Selected = library.Apps.Last();
        Assert.False(library.Selected.Found);
        await library.Preview.ExecuteAsync(library.Selected.Cards.First());
        await library.Preview.ExecuteAsync(cards.First());
        Assert.Equal(2, previews.Count);
        await model.Scan.ExecuteAsync(null);
        Assert.Single(model.Files.Selected);
    }

    [Fact]
    public async Task ServerFailureDoesNotHideBundledProfilesOrLoseAppSelection()
    {
        var server = new Mock<IPresetSource>();
        server.Setup(s => s.ListAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException());
        var library = new PresetLibraryViewModel(new BundledPresetSource(), server.Object);
        await library.LoadAsync([]);
        library.Selected = library.Apps.Last();
        var name = library.Selected.Name;
        await library.LoadAsync([]);
        Assert.Equal(name, library.Selected!.Name);
        Assert.NotEmpty(library.Warning);
        Assert.NotEmpty(library.Selected.Cards);
    }

    [Fact]
    public async Task CsProfilesMatchOnlySupportedAccountFiles()
    {
        using var temp = new TestFolder();
        const string slot = "Steam/userdata/123/730/local/cfg/cs2_user_convars_0_slot0.vcfg";
        temp.Write("dst", slot, "cl_crosshairsize 5\nsensitivity 1\n");
        temp.Write("dst", TestFolder.SteamKeys, "bind");
        var library = new PresetLibraryViewModel(new BundledPresetSource(), new ServerPresetSource());
        await library.LoadAsync(temp.Pc("dst").Scan());
        Assert.Equal("Counter-Strike 2", library.Selected!.Name);
        foreach (var card in library.Selected.Cards)
        {
            var editor = new ConfigEditorViewModel(card.Preset.App, card.Files, () => false,
                (_, _) => false, preset: card.Preset);
            await editor.SelectFile.ExecuteAsync(Assert.Single(card.Files));
            Assert.Equal("cl_crosshairsize", Assert.Single(editor.Rows, row => row.Changed).Key);
        }
    }

    [Fact]
    public async Task InvalidPresetCannotPartiallyApply()
    {
        using var temp = new TestFolder();
        temp.Write("dst", Video, Original);
        var file = Assert.Single(temp.Pc("dst").Scan());
        var invalid = new ConfigPreset(file.App, "Broken", "", "videoconfig.txt",
            new() { ["setting.shadow_enable"] = 0, ["setting.mat_forceaniso"] = 13 });
        var editor = new ConfigEditorViewModel(file.App, [file], () => false, (_, _) => false, preset: invalid);
        await editor.SelectFile.ExecuteAsync(file);
        Assert.True(editor.Error);
        Assert.False(editor.Dirty);
        Assert.Equal(Original, temp.Read(Video));
    }
}
