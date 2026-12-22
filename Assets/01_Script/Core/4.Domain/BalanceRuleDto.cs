using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 한 건. rule_data의 모양은 기능마다 다르다.
[Preserve]
public class BalanceRuleDto
{
    [Preserve]
    [JsonPropertyName("system_type")]
    public string SystemType { get; set; }

    [Preserve]
    [JsonPropertyName("content_id")]
    public string ContentId { get; set; }

    [Preserve]
    [JsonPropertyName("rule_level")]
    public int RuleLevel { get; set; }

    [Preserve]
    [JsonPropertyName("rule_data")]
    public JsonElement RuleData { get; set; }
}
