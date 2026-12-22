using System;
using Cysharp.Threading.Tasks;

public class SellAndStoreUseCase
{
    private readonly StorageManager _storage;
    private readonly PlaySaleEffectUseCase _saleEffect;

    public SellAndStoreUseCase(StorageManager storage, PlaySaleEffectUseCase saleEffect)
    {
        _storage = storage;
        _saleEffect = saleEffect;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<SalePreview, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        return _storage.SellAndStoreAsync(index, confirm, async result =>
        {
            await _saleEffect.ExecuteAsync(_storage.Summary(result.Sale));
            await play(result);
        });
    }
}
