using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Scenarios;

[Trait("Category", "Scenarios")]
public sealed class WorkflowTests
{
    sealed class Dialogs(TestFolder folder) : IUserInteraction
    {
        public bool EditConfig(string app, List<Config> files) => throw new NotSupportedException();
        public bool Accept = true;
        public List<string> Messages { get; } = [];
        public string? OpenZip() => folder.Zip;
        public string? SaveZip() => folder.Zip;
        public AddRequest? ChooseApplication(IEnumerable<string> names) => null;
        public string[] PickFiles(string app) => [];
        public string? PickFolder(string title, string? initial = null) => null;
        public void Reveal(string path) { }
        public bool Ask(string title, string message, string? action = null, bool destructive = false,
            string? warning = null, IEnumerable<string>? paths = null)
        {
            Messages.Add(title + " " + message);
            return Accept;
        }
    }

    [Fact]
    public async Task RoundTripAsync()
    {
        using var t = new TestFolder();
        var dialogs = new Dialogs(t);
        MainViewModel Window(string machine) => new(dialogs, () => t.Pc(machine),
            (_, _) => Task.CompletedTask, () => t.Backups);

        t.Write("src", TestFolder.Settings, "source");
        t.Write("src", TestFolder.Bindings, "keys");
        t.Write("dst", TestFolder.Settings, "old");
        var source = Window("src");
        await RunAsync(source, source.Scan);
        source.Files.ToggleAll.Execute(null);
        await RunAsync(source, source.Transfer);
        Assert.True(File.Exists(t.Zip), "Export command failed");

        var target = Window("dst");
        await RunAsync(target, target.Open);
        Assert.True(target.IsImport && target.Files.Groups.Single().Expanded, "Import did not expand");
        target.Files.Groups.Single().Rows.Single(row => row.Exists).Toggle.Execute(null);
        dialogs.Accept = false;
        await RunAsync(target, target.Transfer);
        Assert.True(t.Read(TestFolder.Settings) == "old" && target.Files.HasSelection, "Cancellation lost state");
        dialogs.Accept = true;
        await RunAsync(target, target.Transfer);
        Assert.True(t.Read(TestFolder.Settings) == "source", string.Join(" / ", dialogs.Messages));
        Assert.True(!File.Exists(t.At("dst", TestFolder.Bindings)), "Imported unchecked file");
        Assert.True(target.Files.Groups.Single().Rows.Count(row => row.Imported) == 1, "Missing status");
        await RunAsync(target, target.Backups);
        Assert.True(target.IsHistory && target.VisibleItems.Count() == 1, "No backup card");
        target.Query = "PUBG";
        Assert.True(!target.VisibleItems.Any(), "History filter ignored");
        target.Query = "VS Code";
        var card = (BackupCardViewModel)target.VisibleItems.Single();
        card.Toggle.Execute(null);
        Assert.True(card.IsExpanded, "Backup did not expand");
        await RunAsync(target, card.Restore);
        Assert.True(target.IsImport && target.Query == "", "Restore kept stale search");
        target.Files.ToggleAll.Execute(null);
        await RunAsync(target, target.Transfer);
        Assert.True(t.Read(TestFolder.Settings) == "old", "Restore failed");
    }

    [Fact]
    public async Task HistoryFailureAsync()
    {
        using var t = new TestFolder();
        t.Write("src", TestFolder.Settings, "source");
        var dialogs = new Dialogs(t);
        var model = new MainViewModel(dialogs, () => t.Pc("src"), (_, _) => Task.CompletedTask,
            () => throw new IOException("Backup storage unavailable"));
        await RunAsync(model, model.Scan);
        await RunAsync(model, model.Files.ToggleAll);
        await RunAsync(model, model.Backups);
        Assert.True(model.IsExport && model.Files.HasSelection, "Load error changed the current page");
        Assert.True(dialogs.Messages.Single().Contains("Backup storage unavailable"), "Missing failure notification");
    }

    static async Task RunAsync(MainViewModel model, RelayCommand command)
    {
        Assert.True(command.CanExecute(null), "Disabled command");
        await command.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True(model.Ready, "Command did not return to idle");
    }
}
