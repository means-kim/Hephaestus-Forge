using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// state_changes.run
[Preserve]
public class RunProgressDto
{
    [Preserve]
    [JsonPropertyName("highest_level")]
    public int HighestLevel { get; set; }

    [Preserve]
    [JsonPropertyName("forge_stage")]
    public int ForgeStage { get; set; }
}
