using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 계정 기본 정보
[Preserve]
public class ProfileDto
{
    [Preserve]
    [JsonPropertyName("login_id")]
    public string LoginId { get; set; }

    [Preserve]
    [JsonPropertyName("is_developer")]
    public bool IsDeveloper { get; set; }
}
