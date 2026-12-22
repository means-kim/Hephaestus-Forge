using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 분석 참여 설정
[Preserve]
public class AnalyticsPreferenceDto
{
    [Preserve]
    [JsonPropertyName("participation_status")]
    public string ParticipationStatus { get; set; }

    [Preserve]
    [JsonPropertyName("notice_version")]
    public string NoticeVersion { get; set; }
}
