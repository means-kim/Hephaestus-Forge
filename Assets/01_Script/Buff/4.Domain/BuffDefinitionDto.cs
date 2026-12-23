using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 파괴 버프의 이름과 효과 종류 (buff_definitions)
[Preserve]
public class BuffDefinitionDto
{
    [Preserve]
    [JsonPropertyName("buff_id")]
    public string BuffId { get; set; }

    [Preserve]
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [Preserve]
    [JsonPropertyName("effect_type")]
    public string EffectType { get; set; }
}
