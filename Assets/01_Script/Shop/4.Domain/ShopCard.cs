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
    public bool CanBuy => State == ShopPurchaseState.Available || State == ShopPurchaseState.ReplaceAvailable;
    public string PriceLabel => State == ShopPurchaseState.InsufficientEther
        ? $"<color=#FF6666>{Relic.Price} 에테르</color>" : $"{Relic.Price} 에테르";

    public string Description(bool compact = false)
    {
        string synergy = HighlightSynergy ? "\n시너지 완성 가능" : "";
        if (compact)
        {
            // 툴팁은 가격이 이름 뒤에 이어지므로 값과 단위가 다른 줄로 갈라지지 않게 묶는다.
            return $"{Relic.Name} · <nobr>{PriceLabel}</nobr>\n{Relic.EffectText}{synergy}";
        }
        // 팝업은 이름이 따로 있고 살 수 있으면 버튼에 가격이 있다. 사지 못한 상품만 가격 줄을 넣는다.
        string price = CanBuy || Slot.IsPurchased ? "" : $"{PriceLabel}\n";
        return $"{price}{Relic.EffectText}{synergy}";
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
