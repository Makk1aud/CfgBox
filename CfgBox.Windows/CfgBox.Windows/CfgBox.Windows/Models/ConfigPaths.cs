namespace CfgBox.Windows.Models;

public sealed record ConfigPaths(
    string RootFolder,
    string GeneralFile,
    string SavedConfigsFolder,
    string ProfilePattern);
