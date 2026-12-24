using System;
using System.Linq;

public class ShopCard
{
    public ShopSlotDto Slot { get; set; }
    public RelicDto Relic { get; set; }
    public ShopPurchaseState State { get; private set; }
    public int Missing { get; private set; }
    public bool IsFresh => Slot.IsNewSlot && CanShowNew;
    private bool CanShowNew => !Slot.IsPurchased && !Slot.IsLocked;
    public bool HighlightSynergy => !Slot.IsPurchased && Candidates.Length > 0;
    public string PriceLabel => State == ShopPurchaseState.InsufficientEther
        ? $"<color=#FF6666>{Relic.Price} 에테르</color>" : $"{Relic.Price} 에테르";

    public string Description(bool compact = false)
    {
        // 팝업은 긴 이름 뒤에 가격 단위 한 글자만 다음 줄로 밀리지 않도록 가격 줄을 분리한다.
        string separator = compact ? " · " : "\n";
        // 툴팁은 가격이 이름 뒤에 이어지므로 값과 단위가 다른 줄로 갈라지지 않게 묶는다.
        string price = compact ? $"<nobr>{PriceLabel}</nobr>" : PriceLabel;
        string synergy = HighlightSynergy ? "\n시너지 완성 가능" : "";
        return $"{Relic.Name}{separator}{price}\n{Relic.EffectText}{synergy}";
    }
    public ShopReplacement[] Choices { get; set; } = Array.Empty<ShopReplacement>();
    public SynergyPreview Synergy { get; set; }
    public string[] Candidates { get; set; } = Array.Empty<string>();

    public void Evaluate(bool owned, bool hasSpace, int ether)
    {
        Missing = Math.Max(0, Relic.Price - ether);
        if (Slot.IsPurchased)
        {
            State = ShopPurchaseState.Purchased;
        }
        else if (owned)
        {
            State = ShopPurchaseState.Unavailable;
        }
        else if (hasSpace && Missing == 0)
        {
            State = ShopPurchaseState.Available;
        }
        else if (Choices.Any(x => x.Missing == 0))
        {
            State = ShopPurchaseState.ReplaceAvailable;
        }
        else
        {
            State = ShopPurchaseState.InsufficientEther;
        }
    }
}
