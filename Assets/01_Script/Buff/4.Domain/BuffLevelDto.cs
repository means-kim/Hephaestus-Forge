using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 파괴 버프의 레벨별 수치 (buff_levels)
[Preserve]
public class BuffLevelDto
{
    [Preserve]
    [JsonPropertyName("buff_id")]
    public string BuffId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    // 확률은 0.05가 5%p이고, 수치가 없는 버프는 null이다.
    [Preserve]
    [JsonPropertyName("effect_value")]
    public decimal? EffectValue { get; set; }
}
