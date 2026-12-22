// 판매 연출과 재화 알림에 쓸 값
public class SaleSummary
{
    public SaleSummary(SellResponseDto response, CurrencyBalance balance)
    {
        Gold = response.TotalGold;
        HasNewEquipment = response.NewEquipmentId.HasValue;
        IsShopRefreshed = response.IsShopRefreshed;
        string reason = GetReason(response.SaleType);
        Changes = new[]
        {
            CreateChange("gold", reason, response.TotalGold, response.GoldOverflow, balance.Gold),
            CreateChange("ether", reason, response.TotalEther, response.EtherOverflow, balance.Ether)
        };
    }

    public long Gold { get; }

    public bool HasNewEquipment { get; }

    public bool IsShopRefreshed { get; }

    public CurrencyChangeDto[] Changes { get; }

    // 서버가 재화 원장에 남기는 원인과 같은 이름을 쓴다.
    private static string GetReason(string saleType)
    {
        return saleType switch
        {
            "auto" => "auto_sale",
            "bulk" => "bulk_sale",
            _ => "equipment_sale"
        };
    }

    private static CurrencyChangeDto CreateChange(string currency, string reason, long actual, long overflow, long current)
    {
        return new CurrencyChangeDto
        {
            Currency = currency,
            Reason = reason,
            Requested = actual + overflow,
            Actual = actual,
            Overflow = overflow,
            Previous = current - actual,
            Current = current
        };
    }
}
