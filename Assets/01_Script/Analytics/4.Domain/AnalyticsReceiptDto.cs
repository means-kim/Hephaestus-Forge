using System.Collections.Generic;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// submit_events의 응답
[Preserve]
public class AnalyticsReceiptDto
{
    [Preserve]
    [JsonPropertyName("events")]
    public List<AnalyticsEventReceiptDto> Events { get; set; }
}
