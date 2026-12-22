using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 처음 도전하거나 지나간 10단위 구간
[Preserve]
public class EnhanceSpecialDto
{
    [Preserve]
    [JsonPropertyName("boundaries")]
    public int[] Boundaries { get; set; }

    // 타격 전에 재생할지 여부. 아니면 결과를 공개할 때 재생한다.
    [Preserve]
    [JsonPropertyName("is_pre_strike")]
    public bool IsPreStrike { get; set; }
}
