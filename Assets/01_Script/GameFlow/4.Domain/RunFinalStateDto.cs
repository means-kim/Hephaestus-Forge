using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RunFinalStateDto
{
    [Preserve]
    [JsonPropertyName("gold")]
    public long Gold { get; set; }

    [Preserve]
    [JsonPropertyName("ether")]
    public int Ether { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("highest_level")]
    public int HighestLevel { get; set; }

    [Preserve]
    [JsonPropertyName("equipment_id")]
    public string EquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("forge_stage")]
    public int ForgeStage { get; set; }

    [Preserve]
    [JsonPropertyName("relics")]
    public UserRelicDto[] Relics { get; set; } = System.Array.Empty<UserRelicDto>();

    [Preserve]
    [JsonPropertyName("active_synergies")]
    public string[] ActiveSynergies { get; set; } = System.Array.Empty<string>();

    [Preserve]
    [JsonPropertyName("codex_growth")]
    public CodexGrowthDto CodexGrowth { get; set; }

    [Preserve]
    [JsonPropertyName("statistics")]
    public RunLifetimeDto Statistics { get; set; }

    [Preserve]
    [JsonPropertyName("new_records")]
    public string[] NewRecords { get; set; } = System.Array.Empty<string>();
}
