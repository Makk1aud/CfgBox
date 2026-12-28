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

    public static void RoundTrip(TestFolder t)
    {
        var dialogs = new Dialogs(t);
        MainViewModel Window(string machine) => new(dialogs, () => t.Pc(machine),
            (_, _) => Task.CompletedTask, () => t.Backups);

        t.Write("src", TestFolder.Settings, "source");
        t.Write("src", TestFolder.Bindings, "keys");
        t.Write("dst", TestFolder.Settings, "old");
        var source = Window("src");
        Run(source, source.Scan);
        source.Files.ToggleAll.Execute(null);
        Run(source, source.Transfer);
        Check(File.Exists(t.Zip), "Export command failed");

        var target = Window("dst");
        Run(target, target.Open);
        Check(target.IsImport && target.Files.Groups.Single().Expanded, "Import did not expand");
        target.Files.Groups.Single().Rows.Single(row => row.Exists).Toggle.Execute(null);
        dialogs.Accept = false;
        Run(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "old" && target.Files.HasSelection, "Cancellation lost state");
        dialogs.Accept = true;
        Run(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "source", string.Join(" / ", dialogs.Messages));
        Check(!File.Exists(t.At("dst", TestFolder.Bindings)), "Imported unchecked file");
        Check(target.Files.Groups.Single().Rows.Count(row => row.Imported) == 1, "Missing status");
        Run(target, target.Backups);
        Check(target.IsHistory && target.VisibleItems.Count() == 1, "No backup card");
        target.Query = "PUBG";
        Check(!target.VisibleItems.Any(), "History filter ignored");
        target.Query = "VS Code";
        var card = (BackupCardViewModel)target.VisibleItems.Single();
        card.Toggle.Execute(null);
        Check(card.IsExpanded, "Backup did not expand");
        Run(target, card.Restore);
        Check(target.IsImport && target.Query == "", "Restore kept stale search");
        target.Files.ToggleAll.Execute(null);
        Run(target, target.Transfer);
        Check(t.Read(TestFolder.Settings) == "old", "Restore failed");
    }

    static void Run(MainViewModel model, RelayCommand command)
    {
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChange(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(model.Ready) && model.Ready) idle.TrySetResult();
        }
        Check(command.CanExecute(null), "Disabled command");
        model.PropertyChanged += OnChange;
        try
        {
            command.Execute(null);
            Check(idle.Task.Wait(TimeSpan.FromSeconds(15)), "Command did not return to idle");
        }
        finally { model.PropertyChanged -= OnChange; }
    }
}
