using System;
using Cysharp.Threading.Tasks;

public class SellAndStoreUseCase
{
    private readonly StorageManager _storage;
    private readonly PlaySaleEffectUseCase _saleEffect;
    private readonly PlayEquipmentEffectUseCase _equipmentEffect;

    public SellAndStoreUseCase(StorageManager storage, PlaySaleEffectUseCase saleEffect,
        PlayEquipmentEffectUseCase equipmentEffect = null)
    {
        _storage = storage;
        _saleEffect = saleEffect;
        _equipmentEffect = equipmentEffect;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<SalePreview, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        return _storage.SellAndStoreAsync(index, confirm, async result =>
        {
            await _saleEffect.ExecuteAsync(_storage.Summary(result.Sale));
            if (_equipmentEffect == null)
            {
                await play(result);
                return;
            }
            await UniTask.WhenAll(play(result), _equipmentEffect.ExecuteAsync(EquipmentEffect.NewEquipmentAfterSale));
        });
    }
}
