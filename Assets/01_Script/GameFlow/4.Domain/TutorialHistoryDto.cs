using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class TutorialHistoryDto
{
    [Preserve]
    [JsonPropertyName("first_completed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FirstCompleted { get; set; }

    [Preserve]
    [JsonPropertyName("completed")]
    public string[] Completed { get; set; } = Array.Empty<string>();

    [Preserve]
    [JsonPropertyName("pending")]
    public string[] Pending { get; set; } = Array.Empty<string>();

    [Preserve]
    [JsonPropertyName("skipped")]
    public bool Skipped { get; set; }
}
