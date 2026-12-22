using System;
using Cysharp.Threading.Tasks;

public class ToggleShopLockUseCase
{
    private readonly ShopManager _shop;

    public ToggleShopLockUseCase(ShopManager shop)
    {
        _shop = shop;
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> ExecuteAsync(long version, ShopSlotDto slot,
        Func<ShopResponseDto, UniTask> play = null)
    {
        return _shop.ToggleAsync(version, slot, play);
    }
}
