using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// check_recovery의 결과. 판정은 state_changes.flow로 온다.
[Preserve]
public class RecoveryCheckDto
{
    // 물어본 행동을 하면 강화할 방법이 모두 사라질 수 있다.
    [Preserve]
    [JsonPropertyName("is_last_chance")]
    public bool IsLastChance { get; set; }
}
