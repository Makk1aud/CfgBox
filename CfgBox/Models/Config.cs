namespace CfgBox;

public record Config(string App, string Key, string Label, string Path, long Size)
{
    public bool IsCustom => CustomKey.IsCustom(App, Key);
    public string? FolderKey => CustomKey.Folder(Key);
    internal string? ConfigRoot { get; init; }
    internal string? ArchiveHash { get; init; }
}
