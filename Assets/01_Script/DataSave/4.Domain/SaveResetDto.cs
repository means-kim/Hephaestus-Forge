using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SaveResetDto
{
    [Preserve]
    [JsonPropertyName("reset")]
    public bool Reset { get; set; }
}
