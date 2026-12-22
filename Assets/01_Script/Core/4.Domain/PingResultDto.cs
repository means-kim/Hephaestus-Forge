using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class PingResultDto
{
    [Preserve]
    [JsonPropertyName("request_id")]
    public string RequestId { get; set; }

    [Preserve]
    [JsonPropertyName("user_id")]
    public string UserId { get; set; }
}
