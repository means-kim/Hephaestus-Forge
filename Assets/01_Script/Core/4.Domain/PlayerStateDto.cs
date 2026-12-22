using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 로그인 직후 받는 계정 상태
[Preserve]
public class PlayerStateDto
{
    [Preserve]
    [JsonPropertyName("session_id")]
    public string SessionId { get; set; }

    [Preserve]
    [JsonPropertyName("has_save")]
    public bool HasSave { get; set; }

    [Preserve]
    [JsonPropertyName("profile")]
    public ProfileDto Profile { get; set; }

    [Preserve]
    [JsonPropertyName("analytics")]
    public AnalyticsPreferenceDto Analytics { get; set; }
}
