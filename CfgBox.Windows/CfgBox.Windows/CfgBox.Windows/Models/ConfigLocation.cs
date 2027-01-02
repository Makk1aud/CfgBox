namespace CfgBox.Windows.Models;

public sealed record ConfigLocation(
    string Root,
    string Directory,
    IReadOnlyList<ConfigFile> Files);