using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class ShopRepository
{
    private readonly GameRequestManager _requests;

    public ShopRepository(GameRequestManager requests)
    {
        _requests = requests;
    }

    public virtual UniTask<RpcResponseDto<ShopResponseDto>> RefreshAsync(long version)
    {
        return _requests.SendAsync<ShopResponseDto>("refresh_shop", new Dictionary<string, long> { { "shop_version", version } });
    }

    public virtual UniTask<RpcResponseDto<ShopResponseDto>> ToggleAsync(long version, ShopSlotDto slot)
    {
        return _requests.SendAsync<ShopResponseDto>("toggle_shop_lock", Product(version, slot));
    }

    public virtual UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, int? replace)
    {
        var payload = Product(version, slot);
        if (replace.HasValue)
        {
            payload.Add("replace_relic_slot", replace.Value);
        }

        return _requests.SendAsync<ShopResponseDto>("purchase_relic", payload);
    }

    private static Dictionary<string, object> Product(long version, ShopSlotDto slot)
    {
        return new Dictionary<string, object>
        {
            { "shop_version", version },
            { "slot_index", slot.SlotIndex },
            { "relic_id", slot.RelicId }
        };
    }
}
