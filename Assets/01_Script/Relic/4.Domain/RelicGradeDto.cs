using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicGradeDto
{
    [Preserve]
    [JsonPropertyName("grade")]
    public string Grade { get; set; }

    [Preserve]
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [Preserve]
    [JsonPropertyName("color_hex")]
    public string ColorHex { get; set; }

    [Preserve]
    [JsonPropertyName("acquire_duration")]
    public decimal AcquireDuration { get; set; }
}
