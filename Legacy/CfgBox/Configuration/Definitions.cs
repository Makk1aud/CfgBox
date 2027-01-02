namespace CfgBox;

internal sealed record PathSettings(string CustomFiles, string BackupDirectory, SteamSettings Steam);
internal sealed record SteamSettings(RegistryLocation[] Registry, string Fallback, string Libraries);
internal sealed record RegistryLocation(string Key, string Value);

internal sealed record AppDefinition(string Name, string[] Processes, ConfigLocation[] Locations,
    string? WindowTitlePrefix = null);
internal sealed record ConfigLocation(string Root, string Directory, ConfigRule[] Files);
internal sealed record ConfigRule(string Key, string Label, string? Companion = null, string? CompanionLabel = null);
