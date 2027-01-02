namespace CfgBox.Windows.Models;

public sealed record ConfigFile(
    string Id,
    string Name,
    string Path,
    string Format);