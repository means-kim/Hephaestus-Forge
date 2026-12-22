using System;
using Cysharp.Threading.Tasks;

public class RefreshShopUseCase
{
    private readonly ShopManager _shop;

    public RefreshShopUseCase(ShopManager shop)
    {
        _shop = shop;
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> ExecuteAsync(long version,
        Func<ShopResponseDto, UniTask> play = null)
    {
        return _shop.RefreshAsync(version, play);
    }
}
