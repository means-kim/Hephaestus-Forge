using System;
using Cysharp.Threading.Tasks;

public class StoreEquipmentUseCase
{
    private readonly StorageManager _storage;
    private readonly PlayEquipmentEffectUseCase _equipmentEffect;

    public StoreEquipmentUseCase(StorageManager storage, PlayEquipmentEffectUseCase equipmentEffect = null)
    {
        _storage = storage;
        _equipmentEffect = equipmentEffect;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<StorageResponseDto, UniTask> play)
    {
        // 이동과 함께 새 장비가 모루에 떨어진다. 0.2초짜리 낙하를 쓴다.
        return _storage.StoreAsync(index, result => _equipmentEffect == null
            ? play(result)
            : UniTask.WhenAll(play(result), _equipmentEffect.ExecuteAsync(EquipmentEffect.NewEquipmentAfterSale)));
    }
}
