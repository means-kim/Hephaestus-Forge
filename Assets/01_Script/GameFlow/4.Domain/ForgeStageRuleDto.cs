using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 대장간 단계 하나의 연출. 단계 기준(required_level)은 서버가 판정하므로 여기서 읽지 않는다.
[Preserve]
public class ForgeStageRuleDto
{
    public const string SystemType = "game_start";
    public const string ContentId = "forge_stage";

    // 배경 파일과 같은 키(BG01~BG08). 배경에 딸린 조명·입자·음악·환경음도 함께 정한다.
    [Preserve]
    [JsonPropertyName("presentation_key")]
    public string PresentationKey { get; set; }
}
