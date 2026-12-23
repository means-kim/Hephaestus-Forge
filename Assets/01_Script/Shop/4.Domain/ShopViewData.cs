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
}
