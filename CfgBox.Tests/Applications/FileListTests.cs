using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class FileListTests
{
    static Config File(string app, string key) => new(app, key, key, Path.Combine(app, key), 1024);

    static FileListSnapshot Snapshot(bool incoming, params Config[] files) =>
        new(files.ToList(), incoming, [], new ImportStatus(), []);

    public static void Selection(TestFolder _)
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
        Check(group.Available == 2 && !list.HasSelection && group.All == false, "Unavailable file selected");
        Check(group.Rows[0].Exists && !group.Rows[1].Exists, "Incorrect replacement flags");
        group.Rows[0].Toggle.Execute(null);
        Check(group.All == null && group.Highlight && list.Selected.Single() == existing, "Expected partial selection");
        group.All = true;
        group.Rows[2].Toggle.Execute(null);
        Check(group.All == true && list.Selected.SequenceEqual([existing, added]), "Group selected unavailable row");
        group.All = false;
        Check(!list.HasSelection && !group.Highlight && group.All == false, "Selection did not clear");
    }

    public static void Search(TestFolder _)
    {
        var game = File("Counter-Strike 2", "autoexec.cfg");
        var editor = File("Visual Studio Code", "settings.json");
        var list = new FileListViewModel();
        list.Load(Snapshot(false, game, editor), reset: true);
        list.Filter("  кс 2  ");
        Check(list.Items.OfType<ApplicationViewModel>().Single().Name == game.App, "Alias search failed");
        list.ToggleAll.Execute(null);
        Check(list.Selected.Single() == game, "Selected a filtered-out file");
        list.Filter("vs code");
        Check(list.Summary.Contains("Скрыто 1"), "Hidden selection not reported");
        list.ToggleAll.Execute(null);
        Check(list.Selected.Count == 2, "Selection lost while filtering");
        list.ToggleAll.Execute(null);
        Check(list.Selected.Single() == game, "Deselected an invisible group");
        list.Filter("NoResults123");
        Check(list.Items.Count == 0 && !list.ToggleAll.CanExecute(null), "Empty search remained selectable");
        list.Filter("");
        Check(list.Items.Count == 2 && list.Selected.Single() == game, "Clearing search reset the selection");
    }

    public static void Expansion(TestFolder _)
    {
        var file = File("OBS Studio", "global.ini");
        var snapshot = Snapshot(false, file);
        var list = new FileListViewModel();
        list.Load(snapshot, reset: true);
        var group = list.Groups.Single();
        Check(!group.Expanded && list.Items.Single() == group, "Export group should start collapsed");
        group.Expand.Execute(null);
        Check(list.Items is [ApplicationViewModel, FileRowViewModel, GroupFooter], "Wrong export row order");
        group.All = true;
        list.Load(snapshot with { Selection = list.SelectionKeys() }, reset: false);
        Check(list.Groups.Single().Expanded && list.Selected.Single() == file, "Refresh lost state");
        list.Groups.Single().Expand.Execute(null);
        Check(list.Items.Count == 1 && list.HasSelection, "Collapse dropped the selection");
        list.Load(Snapshot(true, file), reset: true);
        Check(list.Items is [ApplicationViewModel, FileRowViewModel { Last: true }], "Invalid import expansion");
    }

    public static void LargeList(TestFolder _)
    {
        var files = Enumerable.Range(0, 4096).Select(i => File("Deadlock", $"addons/mod{i}.vpk")).ToArray();
        var list = new FileListViewModel();
        list.Load(Snapshot(true, files), reset: true);
        Check(list.Items.Count == 4097 && list.Items.OfType<FileRowViewModel>().Count() == 4096, "Truncated list");
        var group = list.Groups.Single();
        int summaryUpdates = 0;
        list.PropertyChanged += (sender, args) =>
        {
            if (args.PropertyName == nameof(list.Summary)) summaryUpdates++;
        };
        list.ToggleAll.Execute(null);
        Check(group.All == true && list.SelectionKeys().Count == 4096, "Incomplete batch selection");
        Check(summaryUpdates == 1, "Batch selection recalculated summary more than once");
        group.Expand.Execute(null);
        Check(list.Items.Count == 1 && list.Selected.Count == 4096, "Collapsed list kept extra rows or lost selection");
        list.ToggleAll.Execute(null);
        Check(!list.HasSelection && summaryUpdates == 2, "Batch deselection failed");
        var row = group.Rows[123];
        row.Toggle.Execute(null);
        list.Filter("PUBG");
        Check(list.Summary.Contains("1 КБ") && list.Summary.Contains("Скрыто 1"), "Hidden size lost");
        list.Filter("");
        Check(list.Selected.Single() == row.File && group.All == null, "Wrong partial selection");
        group.All = true;
        Check(list.Summary.Contains("4 МБ"), "Repeated selection double-counted bytes");
    }
}
