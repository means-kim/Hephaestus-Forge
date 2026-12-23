using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 안내 하나의 순서와 조건, 연출. 회차의 밸런스 버전마다 다를 수 있다.
[Preserve]
public class TutorialRuleDto
{
    public const string SystemType = "game_start";
    public const string ContentId = "tutorial_guides";

    [Preserve]
    [JsonPropertyName("tutorial_id")]
    public string TutorialId { get; set; }

    [Preserve]
    [JsonPropertyName("display_order")]
    public int DisplayOrder { get; set; }

    [Preserve]
    [JsonPropertyName("trigger")]
    public string Trigger { get; set; }

    // trigger가 level일 때만 쓴다.
    [Preserve]
    [JsonPropertyName("required_level")]
    public int RequiredLevel { get; set; }

    // 문구와 강조 위치를 고르는 키. T01~T14 중 하나다.
    [Preserve]
    [JsonPropertyName("presentation_key")]
    public string PresentationKey { get; set; }
}
