using System.Collections.Generic;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버가 확정한 장비 상태. 응답의 state_changes에 두 값이 함께 온다.
[Preserve]
public class EquipmentSnapshotDto
{
    [Preserve]
    [JsonPropertyName("active_equipment")]
    public EquipmentInstanceDto ActiveEquipment { get; set; }

    // 슬롯 0~4 순서의 5칸이고 빈 칸은 null이다.
    [Preserve]
    [JsonPropertyName("storage")]
    public List<EquipmentInstanceDto> Storage { get; set; }
}
