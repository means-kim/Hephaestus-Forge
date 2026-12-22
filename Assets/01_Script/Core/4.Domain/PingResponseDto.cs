using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class PingResponseDto
{
    [Preserve]
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [Preserve]
    [JsonPropertyName("error")]
    public string Error { get; set; }

    [Preserve]
    [JsonPropertyName("result")]
    public PingResultDto Result { get; set; }
}
