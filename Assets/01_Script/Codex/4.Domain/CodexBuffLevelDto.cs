using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexBuffLevelDto
{
    [Preserve]
    [JsonPropertyName("buff_id")]
    public string BuffId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("effect_value")]
    public decimal? EffectValue { get; set; }

    [Preserve]
    [JsonPropertyName("uses")]
    public int? Uses { get; set; }

    [Preserve]
    [JsonPropertyName("duration_ms")]
    public int? DurationMs { get; set; }

    // 도감에는 다음 지급 기준값을 표시한다. 기본 규칙과 이미 받은 버프는 변경하지 않는다.
    public CodexBuffLevelDto ForGrowth(decimal bonus)
    {
        var preview = (CodexBuffLevelDto)MemberwiseClone();
        if (BuffId == "B02" && DurationMs.HasValue)
        {
            preview.DurationMs = Scale(DurationMs.Value, bonus);
        }

        bool scalesUses = BuffId is "B01" or "B03" or "B05" or "B06" or "B08";
        if (scalesUses && Uses.HasValue)
        {
            preview.Uses = Scale(Uses.Value, bonus);
        }

        return preview;
    }

    private static int Scale(int value, decimal bonus)
    {
        return (int)Math.Round(value * (1 + bonus), MidpointRounding.AwayFromZero);
    }
}
