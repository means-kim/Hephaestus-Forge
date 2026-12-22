using System;
using Cysharp.Threading.Tasks;

public class PurchaseRelicUseCase
{
    private readonly ShopManager _shop;

    public PurchaseRelicUseCase(ShopManager shop)
    {
        _shop = shop;
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> ExecuteAsync(long version, ShopSlotDto slot, ShopReplacement replace,
        Func<ShopResponseDto, UniTask> play = null)
    {
        return _shop.PurchaseAsync(version, slot, replace, play);
    }
}
