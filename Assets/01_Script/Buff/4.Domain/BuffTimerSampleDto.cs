using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화 요청에 담아 보내는 B02의 유효 플레이 경과 시간
[Preserve]
public class BuffTimerSampleDto
{
    [Preserve]
    [JsonPropertyName("instance_id")]
    public Guid InstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("elapsed_ms")]
    public long ElapsedMs { get; set; }
}
