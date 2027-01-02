using System.IO;

namespace CfgBox;

internal sealed class ConfigEditorService(Lazy<EditorProfiles> profiles, IConfigStorage storage)
{
    static readonly Lazy<EditorProfiles> BuiltIn = new(() => new EditorProfiles(
        SettingsLoader.Read<Dictionary<string, EditorDefinition[]>>("editors.json"),
        new Dictionary<string, IConfigFormat> { ["numeric"] = new NumericAssignmentFormat() },
        SettingsLoader.Read<Dictionary<string, FieldRule>>));

    internal static ConfigEditorService Default { get; } = new(BuiltIn, new ConfigStorage());

    internal IReadOnlyList<string> SupportedApps => profiles.Value.SupportedApps;
    internal bool Supports(Config file) => profiles.Value.Find(file) != null;

    internal ConfigDocument Load(Config file)
    {
        var profile = profiles.Value.Find(file) ?? throw new InvalidDataException("Для этого файла нет редактора.");
        var text = storage.Read(file.Path);
        var fields = profile.Format.Read(text, profile.Rules.Value);
        return new ConfigDocument(file, text, fields, profile.Format, storage);
    }
}
