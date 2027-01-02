using System.Text.Json;

namespace CfgBox.Windows.Models;

public sealed record ConfigFieldOption(
    JsonElement Value,
    string Name);
