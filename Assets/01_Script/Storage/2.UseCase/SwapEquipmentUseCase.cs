using System;
using Cysharp.Threading.Tasks;

public class SwapEquipmentUseCase
{
    private readonly StorageManager _storage;
    private readonly PlayEquipmentEffectUseCase _equipmentEffect;

    public SwapEquipmentUseCase(StorageManager storage, PlayEquipmentEffectUseCase equipmentEffect = null)
    {
        _storage = storage;
        _equipmentEffect = equipmentEffect;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<StorageViewModel, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        // 꺼낸 장비도 모루 위로 떨어뜨린다. 새로 지급하는 것은 아니다.
        return _storage.SwapAsync(index, confirm, result => _equipmentEffect == null
            ? play(result)
            : UniTask.WhenAll(play(result), _equipmentEffect.ExecuteAsync(EquipmentEffect.NewEquipment)));
    }
}
