public class ShopViewData
{
    public long Version { get; set; }
    public ShopCard[] Cards { get; set; }
    public ShopProbabilityDto Probability { get; set; }
    public int Free { get; set; }
    public int Cost { get; set; }
    public int Ether { get; set; }
    public bool CanRefresh => Ether >= Cost;
    public bool HasNew { get; set; }
    public string RefreshLabel => Free > 0 ? $"무료 {Free}회" : $"{Cost} 에테르";
    public string ProbabilityLabel => $"일반 {Probability.CommonWeight:F2}% / 희귀 {Probability.RareWeight:F2}% / 전설 {Probability.LegendaryWeight:F2}%";
    public bool HasFreshOffer => HasNew && System.Array.Exists(Cards, card => card.IsFresh);
}
