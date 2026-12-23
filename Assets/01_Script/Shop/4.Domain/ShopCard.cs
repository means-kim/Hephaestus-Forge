using System;
using System.Linq;

public class ShopCard
{
    public ShopSlotDto Slot { get; set; }
    public RelicDto Relic { get; set; }
    public ShopPurchaseState State { get; private set; }
    public int Missing { get; private set; }
    public bool HighlightSynergy => !Slot.IsPurchased && Candidates.Length > 0;

    public string Description()
    {
        string price = $"{Relic.Price} 에테르";
        if (State == ShopPurchaseState.InsufficientEther)
        {
            price = $"<color=#FF6666>{price}</color>";
        }

        string synergy = HighlightSynergy ? "\n시너지 완성 가능 · " + string.Join(", ", Candidates) : "";
        return $"{Relic.Name} · {price}\n{Relic.EffectText}{synergy}";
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
