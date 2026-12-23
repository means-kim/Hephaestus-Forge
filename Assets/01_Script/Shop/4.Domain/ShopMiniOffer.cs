public class ShopMiniOffer
{
    public ShopMiniOffer(ShopCard card, RelicGradeDto grade, bool hasNew)
    {
        var slot = card.Slot;
        var relic = card.Relic;
        AssetKey = relic.AssetKey;
        Border = grade.ColorHex;
        Purchased = slot.IsPurchased;
        Label = Purchased ? "구매 완료" : card.PriceLabel;
        Locked = slot.IsLocked;
        Legendary = !slot.IsPurchased && relic.Grade == "legendary";
        Candidate = !slot.IsPurchased && card.Candidates.Length > 0;
        bool drawn = slot.IsNewSlot && !slot.IsLocked;
        bool unread = hasNew && !Purchased;
        Fresh = unread && drawn;
        Tooltip = $"{grade.Name} · {card.Description(compact: true)}";
    }

    public string AssetKey { get; }
    public string Border { get; }
    public string Label { get; }
    public bool Purchased { get; }
    public bool Locked { get; }
    public bool Legendary { get; }
    public bool Candidate { get; }
    public bool Fresh { get; }
    public string Tooltip { get; }
}
