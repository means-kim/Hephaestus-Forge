using System;
using Cysharp.Threading.Tasks;

public class MoveStorageSlotUseCase
{
    private readonly StorageManager _storage;

    public MoveStorageSlotUseCase(StorageManager storage)
    {
        _storage = storage;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int from, int to, Func<StorageResponseDto, UniTask> play)
    {
        return _storage.MoveAsync(from, to, play);
    }
}
