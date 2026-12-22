using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 버프를 얻거나 쓰거나 끝낸 기록 한 건
[Preserve]
public class BuffEventDto
{
    [Preserve]
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [Preserve]
    [JsonPropertyName("instance_id")]
    public Guid? InstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("buff_id")]
    public string BuffId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("before_uses")]
    public int? BeforeUses { get; set; }

    [Preserve]
    [JsonPropertyName("after_uses")]
    public int? AfterUses { get; set; }

    [Preserve]
    [JsonPropertyName("reason")]
    public string Reason { get; set; }
}
