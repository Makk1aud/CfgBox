namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class SearchAliasTests
{
    [Fact]
    public void AliasFilterPreservesHiddenSelection()
    {
        static Config File(string app, string key) => new(app, key, key, Path.Combine(app, key), 1024);
        var game = File("Counter-Strike 2", "autoexec.cfg");
        var editor = File("Visual Studio Code", "settings.json");
        var list = new FileListViewModel();
        list.Load(new([game, editor], false, [], new(), []), reset: true);
        list.Filter("  кс 2  ");
        Assert.True(list.Items.OfType<ApplicationViewModel>().Single().Name == game.App, "Alias search failed");
        list.ToggleAll.Execute(null);
        Assert.True(list.Selected.Single() == game, "Selected a filtered-out file");
        list.Filter("vs code");
        Assert.True(list.Summary.Contains("Скрыто 1"), "Hidden selection not reported");
        list.ToggleAll.Execute(null);
        Assert.True(list.Selected.Count == 2, "Selection lost while filtering");
        list.ToggleAll.Execute(null);
        Assert.True(list.Selected.Single() == game, "Deselected an invisible group");
        list.Filter("NoResults123");
        Assert.True(list.Items.Count == 0 && !list.ToggleAll.CanExecute(null), "Empty search remained selectable");
        list.Filter("");
        Assert.True(list.Items.Count == 2 && list.Selected.Single() == game, "Clearing search reset the selection");
    }
}
