// 재화가 바뀐 원인. 서버의 p_reason과 1:1로 대응한다.
public enum CurrencyReason
{
    InitialReward,
    EquipmentSale,
    AutoSale,
    BulkSale,
    EnhancementCost,
    GreatSuccessRefund,
    RelicPurchase,
    RelicRefund,
    ShopRefresh,
    RelicEffect,
    SynergyEffect,
    EmergencyRecovery
}
