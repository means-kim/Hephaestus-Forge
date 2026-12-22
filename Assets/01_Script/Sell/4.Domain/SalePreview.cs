using System.Collections.Generic;

// 판매 버튼과 확인창에 보일 값
public class SalePreview
{
    public SalePreview(
        IReadOnlyList<EquipmentDisplay> equipments, long gold, int ether, SaleConfirmLevel confirmLevel, IReadOnlyList<string> lostEffectIds)
    {
        Equipments = equipments;
        Gold = gold;
        Ether = ether;
        ConfirmLevel = confirmLevel;
        LostEffectIds = lostEffectIds;
    }

    public IReadOnlyList<EquipmentDisplay> Equipments { get; }

    public long Gold { get; }

    public int Ether { get; }

    public SaleConfirmLevel ConfirmLevel { get; }

    // 판매하면 사라질 B04, B07, SB04
    public IReadOnlyList<string> LostEffectIds { get; }
}
