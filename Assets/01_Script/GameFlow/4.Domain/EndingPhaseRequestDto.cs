using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 엔딩 진행 저장과 결과 확인에서 같은 요청 형식을 사용한다.
[Preserve]
public class EndingPhaseRequestDto
{
    [Preserve]
    public EndingPhaseRequestDto(string runId, string phase)
    {
        RunId = runId;
        Phase = phase;
    }

    [Preserve]
    [JsonPropertyName("run_id")]
    public string RunId { get; }

    [Preserve]
    [JsonPropertyName("phase")]
    public string Phase { get; }
}
