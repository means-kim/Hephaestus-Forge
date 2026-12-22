using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화로 바뀐 외형
[Preserve]
public class EnhanceEvolutionDto
{
    [Preserve]
    [JsonPropertyName("is_evolution")]
    public bool IsEvolution { get; set; }

    [Preserve]
    [JsonPropertyName("first_reached_indices")]
    public int[] FirstReachedIndices { get; set; }

    [Preserve]
    [JsonPropertyName("is_grade_changed")]
    public bool IsGradeChanged { get; set; }
}
