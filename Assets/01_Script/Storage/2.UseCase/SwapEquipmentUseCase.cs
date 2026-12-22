using System;
using Cysharp.Threading.Tasks;

public class SwapEquipmentUseCase
{
    private readonly StorageManager _storage;

    public SwapEquipmentUseCase(StorageManager storage)
    {
        _storage = storage;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> ExecuteAsync(int index,
        Func<StorageViewModel, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        return _storage.SwapAsync(index, confirm, play);
    }
}
