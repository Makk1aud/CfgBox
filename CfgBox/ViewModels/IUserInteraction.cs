namespace CfgBox;

public sealed record AddRequest(string App, bool Folder);
public interface IUserInteraction
{
    bool EditConfig(string app, List<Config> files);
    string? OpenZip();
    string? SaveZip();
    AddRequest? ChooseApplication(IEnumerable<string> names);
    string[] PickFiles(string app);
    string? PickFolder(string title, string? initial = null);
    void Reveal(string path);
    bool Ask(string title, string message, string? action = null, bool destructive = false,
        string? warning = null, IEnumerable<string>? paths = null);
}
