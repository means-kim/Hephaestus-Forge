using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 currency/currency_config
[Preserve]
public class CurrencyConfigDto
{
    public const string SystemType = "currency";
    public const string ContentId = "currency_config";

    [Preserve]
    [JsonPropertyName("initial_gold")]
    public long InitialGold { get; set; }

    [Preserve]
    [JsonPropertyName("initial_ether")]
    public int InitialEther { get; set; }

    [Preserve]
    [JsonPropertyName("max_gold")]
    public long MaxGold { get; set; }

    [Preserve]
    [JsonPropertyName("max_ether")]
    public int MaxEther { get; set; }

    [Preserve]
    [JsonPropertyName("gold_warning_multiplier")]
    public int GoldWarningMultiplier { get; set; }

    [Preserve]
    [JsonPropertyName("display_decimal_places")]
    public int DisplayDecimalPlaces { get; set; }

    // 알림을 보여 주는 시간(초). 임시값이다.
    [Preserve]
    [JsonPropertyName("notice_duration")]
    public float NoticeDuration { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
