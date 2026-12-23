using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class BuffPresentationDto
{
    [Preserve]
    [JsonPropertyName("buff_normal_seen")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Normal { get; set; }

    [Preserve]
    [JsonPropertyName("buff_special_seen")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Special { get; set; }
}
