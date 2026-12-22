using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicChangesDto
{
    [Preserve]
    [JsonPropertyName("relics")]
    public UserRelicDto[] Relics { get; set; }

    [Preserve]
    [JsonPropertyName("enhance")]
    public JsonElement Enhance { get; set; }
}
