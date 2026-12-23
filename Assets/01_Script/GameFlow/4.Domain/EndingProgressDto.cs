using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class EndingProgressDto
{
    [Preserve]
    [JsonPropertyName("run_result")]
    public RunResultDto Report { get; set; }
}
