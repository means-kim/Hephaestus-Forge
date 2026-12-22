using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class MoveRelicResponseDto
{
    [Preserve]
    [JsonPropertyName("from_slot")]
    public int FromSlot { get; set; }

    [Preserve]
    [JsonPropertyName("to_slot")]
    public int ToSlot { get; set; }

    [Preserve]
    [JsonPropertyName("is_swapped")]
    public bool IsSwapped { get; set; }
}
