using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 상점에서 확인한 상품. 회차는 요청의 run_id로 확인한다.
[Preserve]
public class ShopSeenDto
{
    [Preserve]
    [JsonPropertyName("seen_version")]
    public long SeenVersion { get; set; }
}
