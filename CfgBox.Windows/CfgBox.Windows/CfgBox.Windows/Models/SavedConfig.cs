using System.Text.Json;
using System.Text.Json.Serialization;

namespace CfgBox.Windows.Models;

public sealed record SavedConfig(
    string Id,
    string Name,
    bool IsManual,
    string ConfigFileId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ConfigField>? Fields = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, JsonElement>? Values = null);
