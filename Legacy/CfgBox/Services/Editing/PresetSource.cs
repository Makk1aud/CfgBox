using System.IO;

namespace CfgBox;

public sealed record ConfigPreset(string App, string Name, string Description, string File,
    Dictionary<string, decimal> Values, bool UseRecommended = false)
{
    internal List<Config> Targets(IEnumerable<Config> files)
    {
        if (!DiscoveryPaths.SafeName(File)) return [];
        var pattern = new FilePattern(File);
        return files.Where(f => f.App == App && !f.IsCustom)
            .Where(f => pattern.Matches(0, Path.GetFileName(f.Key)))
            .Where(ConfigEditorService.Default.Supports).ToList();
    }
}

public interface IPresetSource
{
    Task<IReadOnlyList<ConfigPreset>> ListAsync(CancellationToken cancellation);
}

internal sealed class BundledPresetSource : IPresetSource
{
    public Task<IReadOnlyList<ConfigPreset>> ListAsync(CancellationToken cancellation) =>
        Task.Run<IReadOnlyList<ConfigPreset>>(() => SettingsLoader.Read<ConfigPreset[]>("presets.json"), cancellation);
}

// No endpoint is configured yet. The bundled library works without a connection.
internal sealed class ServerPresetSource : IPresetSource
{
    public Task<IReadOnlyList<ConfigPreset>> ListAsync(CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<ConfigPreset>>([]);
}
