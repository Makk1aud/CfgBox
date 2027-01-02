using System.Text.Json.Serialization;

namespace CfgBox.Windows.Models;

[JsonConverter(typeof(JsonStringEnumConverter<ConfigFieldType>))]
public enum ConfigFieldType
{
    Boolean,
    Integer,
    Decimal,
    String,
    Enum,
    Color,
    Key
}
