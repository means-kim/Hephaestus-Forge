using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class StorageConfigDto
{
    [Preserve]
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [Preserve]
    [JsonPropertyName("slot_count")]
    public int SlotCount { get; set; }

    [Preserve]
    [JsonPropertyName("store_duration")]
    public float StoreDuration { get; set; }

    [Preserve]
    [JsonPropertyName("swap_duration")]
    public float SwapDuration { get; set; }

    [Preserve]
    [JsonPropertyName("drag_return_duration")]
    public float DragReturnDuration { get; set; }

    [Preserve]
    [JsonPropertyName("drag_threshold_px")]
    public int DragThresholdPx { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
