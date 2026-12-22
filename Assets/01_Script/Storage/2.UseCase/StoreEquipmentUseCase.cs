using System;
using Cysharp.Threading.Tasks;

public class StoreEquipmentUseCase
{
    private readonly StorageManager _storage;

    public StoreEquipmentUseCase(StorageManager storage)
    {
        _storage = storage;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<StorageResponseDto, UniTask> play)
    {
        return _storage.StoreAsync(index, play);
    }
}
