using System.Text.Json;

// 여러 기능의 상태가 함께 바뀌는 응답(강화, 판매)을 각 Manager에 나눠 반영한다. 강화 상태는 EnhanceManager가 따로 받는다.
public class RunStateManager
{
    private readonly CurrencyManager _currencyManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly RelicManager _relicManager;
    private readonly SynergyManager _synergyManager;
    private readonly BuffManager _buffManager;
    private readonly ShopManager _shopManager;

    public RunStateManager(
        CurrencyManager currencyManager, EquipmentManager equipmentManager, RelicManager relicManager,
        SynergyManager synergyManager, BuffManager buffManager, ShopManager shopManager)
    {
        _currencyManager = currencyManager;
        _equipmentManager = equipmentManager;
        _relicManager = relicManager;
        _synergyManager = synergyManager;
        _buffManager = buffManager;
        _shopManager = shopManager;
    }

    public void Apply(JsonElement stateChanges)
    {
        // 장비가 바뀌었다는 알림을 받은 화면이 유물과 버프를 읽으므로 그것부터 반영한다.
        if (stateChanges.TryGetProperty("relics", out _))
        {
            _relicManager.Apply(stateChanges.Deserialize<RelicChangesDto>());
        }

        if (stateChanges.TryGetProperty("synergy", out JsonElement synergy))
        {
            _synergyManager.ApplyPending(synergy.GetProperty("pending").Deserialize<PendingEffectDto[]>());
        }

        _buffManager.ApplyStateChanges(stateChanges);
        _equipmentManager.ApplyStateChanges(stateChanges);
        _currencyManager.ApplyStateChanges(stateChanges);
        if (stateChanges.TryGetProperty("shop", out JsonElement shop))
        {
            _shopManager.Restore(shop.Deserialize<ShopStateDto>());
        }
    }
}
