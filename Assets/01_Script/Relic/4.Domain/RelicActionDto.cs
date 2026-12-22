using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicActionDto
{
    [Preserve]
    [JsonPropertyName("changed")]
    public UserRelicDto[] Changed { get; set; }

    [Preserve]
    [JsonPropertyName("removed")]
    public RelicEventDto[] Removed { get; set; }

    [Preserve]
    [JsonPropertyName("events")]
    public RelicEventDto[] Events { get; set; }
}
