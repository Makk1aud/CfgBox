using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class WorkflowTests
{
    sealed class Dialogs(TestFolder folder) : IUserInteraction
    {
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

    public static async Task RoundTripAsync(TestFolder t)
    {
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
        Check(File.Exists(t.Zip), "Export command failed");

        var target = Window("dst");
        await RunAsync(target, target.Open);
        Check(target.IsImport && target.Files.Groups.Single().Expanded, "Import did not expand");
        target.Files.Groups.Single().Rows.Single(row => row.Exists).Toggle.Execute(null);
        dialogs.Accept = false;
        await RunAsync(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "old" && target.Files.HasSelection, "Cancellation lost state");
        dialogs.Accept = true;
        await RunAsync(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "source", string.Join(" / ", dialogs.Messages));
        Check(!File.Exists(t.At("dst", TestFolder.Bindings)), "Imported unchecked file");
        Check(target.Files.Groups.Single().Rows.Count(row => row.Imported) == 1, "Missing status");
        await RunAsync(target, target.Backups);
        Check(target.IsHistory && target.VisibleItems.Count() == 1, "No backup card");
        target.Query = "PUBG";
        Check(!target.VisibleItems.Any(), "History filter ignored");
        target.Query = "VS Code";
        var card = (BackupCardViewModel)target.VisibleItems.Single();
        card.Toggle.Execute(null);
        Check(card.IsExpanded, "Backup did not expand");
        await RunAsync(target, card.Restore);
        Check(target.IsImport && target.Query == "", "Restore kept stale search");
        target.Files.ToggleAll.Execute(null);
        await RunAsync(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "old", "Restore failed");
    }

    public static async Task HistoryFailureAsync(TestFolder t)
    {
        t.Write("src", TestFolder.Settings, "source");
        var dialogs = new Dialogs(t);
        var model = new MainViewModel(dialogs, () => t.Pc("src"), (_, _) => Task.CompletedTask,
            () => throw new IOException("Backup storage unavailable"));
        await RunAsync(model, model.Scan);
        await RunAsync(model, model.Files.ToggleAll);
        await RunAsync(model, model.Backups);
        Check(model.IsExport && model.Files.HasSelection, "Load error changed the current page");
        Check(dialogs.Messages.Single().Contains("Backup storage unavailable"), "Missing failure notification");
    }

    static async Task RunAsync(MainViewModel model, RelayCommand command)
    {
        Check(command.CanExecute(null), "Disabled command");
        await command.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(15));
        Check(model.Ready, "Command did not return to idle");
    }
}
