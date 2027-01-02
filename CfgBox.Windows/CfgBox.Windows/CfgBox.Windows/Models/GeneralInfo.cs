namespace CfgBox.Windows.Models;

public record GeneralInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? Category { get; init; }
    public required int Version { get; init; }
    public IReadOnlyList<string> Processes { get; init; } = [];
    public required IReadOnlyList<ConfigLocation> Locations { get; init; }
}