using System.Collections.Generic;
using System.Linq;

// 판매 확인창 문구
public static class SaleMessage
{
    private const string Question = "해당 장비를 판매하시겠습니까?";
    private const string FinalWarning = "최종 강화까지 단 한 단계 남았습니다.\n현재 장비는 골드 소모 없이 +100강에 도전할 수 있습니다.\n"
        + "판매한 장비는 복구할 수 없습니다.\n정말 판매하시겠습니까?";

    public static string GetQuestion(SaleConfirmLevel level, int count = 1)
    {
        if (count > 1)
        {
            return $"선택한 장비 {count}개를 모두 판매하시겠습니까?\n판매한 장비는 복구할 수 없습니다.";
        }

        return level == SaleConfirmLevel.SpecialWarning ? FinalWarning : Question;
    }

    public static string GetEquipments(IReadOnlyList<EquipmentDisplay> equipments)
    {
        return equipments.Count == 1
            ? $"+{equipments[0].Level} {equipments[0].Name}\n{equipments[0].GradeName}"
            : $"장비 {equipments.Count}개\n{string.Join(", ", equipments.Select(equipment => $"+{equipment.Level} {equipment.GradeName}"))}";
    }

    // 확인창에서는 등급색으로 적고 둘째 줄은 작게 쓴다.
    public static string GetColoredEquipments(IReadOnlyList<EquipmentDisplay> equipments)
    {
        EquipmentDisplay first = equipments[0];
        return equipments.Count == 1
            ? $"{Paint(first, first.Name)}\n<size=26>{first.GradeName}</size>"
            : $"장비 {equipments.Count}개\n<size=26>{string.Join(", ", equipments.Select(equipment => Paint(equipment, equipment.GradeName)))}</size>";
    }

    private static string Paint(EquipmentDisplay equipment, string text)
    {
        return $"<color={equipment.GradeColorHex}>+{equipment.Level} {text}</color>";
    }

    public static string GetReward(SalePreview preview)
    {
        string gold = GoldFormatter.Format(preview.Gold);
        return preview.Ether > 0 ? $"{gold}, {EtherFormatter.Format(preview.Ether)} 에테르" : gold;
    }

    // 사라질 효과가 없으면 빈 글자다.
    public static string GetLostEffects(IReadOnlyList<string> effectIds)
    {
        return effectIds.Count == 0 ? "" : $"판매하면 사라지는 효과\n{string.Join("\n", effectIds.Select(GetEffectName))}";
    }

    private static string GetEffectName(string effectId)
    {
        return effectId switch
        {
            "B04" => "모이라이의 섭리",
            "B07" => "프로메테우스의 신화",
            _ => "계승 장비의 첫 대성공 보장"
        };
    }
}
