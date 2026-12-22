using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버의 재화 지급·차감 결과 한 건
[Preserve]
public class CurrencyChangeDto
{
    [Preserve]
    [JsonPropertyName("currency")]
    public string Currency { get; set; }

    [Preserve]
    [JsonPropertyName("reason")]
    public string Reason { get; set; }

    [Preserve]
    [JsonPropertyName("requested")]
    public long Requested { get; set; }

    [Preserve]
    [JsonPropertyName("actual")]
    public long Actual { get; set; }

    [Preserve]
    [JsonPropertyName("overflow")]
    public long Overflow { get; set; }

    [Preserve]
    [JsonPropertyName("previous")]
    public long Previous { get; set; }

    [Preserve]
    [JsonPropertyName("current")]
    public long Current { get; set; }

    // 이번 회차에서 처음으로 판매 에테르를 받았는지 여부. 차감 결과에는 없다.
    [Preserve]
    [JsonPropertyName("is_first_sale_ether")]
    public bool IsFirstSaleEther { get; set; }
}
