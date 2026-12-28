namespace CfgBox;

public record Config(string App, string Key, string Label, string Path, long Size)
{
    internal string? ArchiveHash { get; init; }
}
