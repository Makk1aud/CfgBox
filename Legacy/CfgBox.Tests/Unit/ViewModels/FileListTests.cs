namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class FileListTests
{
    static Config File(string app, string key) => new(app, key, key, Path.Combine(app, key), 1024);

    static FileListSnapshot Snapshot(bool incoming, params Config[] files) =>
        new(files.ToList(), incoming, [], new ImportStatus(), []);

    [Fact]
    public void Selection()
    {
        var existing = File("OBS Studio", "global.ini");
        var added = File("OBS Studio", "user.ini");
        var missing = File("OBS Studio", "unknown.ini") with { Path = "" };
        var snapshot = Snapshot(true, existing, added, missing);
        snapshot.Existing.Add(existing.Path);
        snapshot.Selection.Add((missing.App, missing.Key));
        var list = new FileListViewModel();
        list.Load(snapshot, reset: true);
        var group = list.Groups.Single();
        Assert.True(group.Available == 2 && !list.HasSelection && group.All == false, "Unavailable file selected");
        Assert.True(group.Rows[0].Exists && !group.Rows[1].Exists, "Incorrect replacement flags");
        group.Rows[0].Toggle.Execute(null);
        Assert.True(group.All == null && group.Highlight && list.Selected.Single() == existing, "Expected partial selection");
        group.All = true;
        group.Rows[2].Toggle.Execute(null);
        Assert.True(group.All == true && list.Selected.SequenceEqual([existing, added]), "Group selected unavailable row");
        group.All = false;
        Assert.True(!list.HasSelection && !group.Highlight && group.All == false, "Selection did not clear");
    }

    [Fact]
    public void Expansion()
    {
        var file = File("OBS Studio", "global.ini");
        var snapshot = Snapshot(false, file);
        var list = new FileListViewModel();
        list.Load(snapshot, reset: true);
        var group = list.Groups.Single();
        Assert.True(!group.Expanded && list.Items.Single() == group, "Export group should start collapsed");
        group.Expand.Execute(null);
        Assert.True(list.Items is [ApplicationViewModel, FileRowViewModel, GroupFooter], "Wrong export row order");
        group.All = true;
        list.Load(snapshot with { Selection = list.SelectionKeys() }, reset: false);
        Assert.True(list.Groups.Single().Expanded && list.Selected.Single() == file, "Refresh lost state");
        list.Groups.Single().Expand.Execute(null);
        Assert.True(list.Items.Count == 1 && list.HasSelection, "Collapse dropped the selection");
        list.Load(Snapshot(true, file), reset: true);
        Assert.True(list.Items is [ApplicationViewModel, FileRowViewModel { Last: true }], "Invalid import expansion");
    }

    [Fact]
    public void LargeList()
    {
        var files = Enumerable.Range(0, 4096).Select(i => File("Deadlock", $"addons/mod{i}.vpk")).ToArray();
        var list = new FileListViewModel();
        list.Load(Snapshot(true, files), reset: true);
        Assert.True(list.Items.Count == 4097 && list.Items.OfType<FileRowViewModel>().Count() == 4096, "Truncated list");
        var group = list.Groups.Single();
        int summaryUpdates = 0;
        list.PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName == nameof(list.Summary)) summaryUpdates++;
        };
        list.ToggleAll.Execute(null);
        Assert.True(group.All == true && list.SelectionKeys().Count == 4096, "Incomplete batch selection");
        Assert.True(summaryUpdates == 1, "Batch selection recalculated summary more than once");
        group.Expand.Execute(null);
        Assert.True(list.Items.Count == 1 && list.Selected.Count == 4096, "Collapsed list kept extra rows or lost selection");
        list.ToggleAll.Execute(null);
        Assert.True(!list.HasSelection && summaryUpdates == 2, "Batch deselection failed");
        var row = group.Rows[123];
        row.Toggle.Execute(null);
        list.Filter("-");
        Assert.True(list.Summary.Contains("1 КБ") && list.Summary.Contains("Скрыто 1"), "Hidden size lost");
        list.Filter("");
        Assert.True(list.Selected.Single() == row.File && group.All == null, "Wrong partial selection");
        group.All = true;
        Assert.True(list.Summary.Contains("4 МБ"), "Repeated selection double-counted bytes");
    }
}
