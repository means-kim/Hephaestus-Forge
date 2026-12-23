using System;

// API-01에 공개 요청이 추가되기 전에는 이동 의도만 판정하고 로컬 장비 배열은 바꾸지 않는다.
public class MoveStorageSlotUseCase
{
    private readonly StorageManager _storage;

    public MoveStorageSlotUseCase(StorageManager storage)
    {
        _storage = storage;
    }

    public event Action<int, Guid, int, Guid?> Requested;

    public bool Execute(int from, int to)
    {
        if (!_storage.Ready || !_storage.Available)
        {
            return false;
        }

        if (Requested == null)
        {
            return false;
        }

        StorageSlots slots = _storage.Slots;
        if (DragDropResolver.Resolve(slots, DragPoint.StorageSlot, from, DragPoint.StorageSlot, to) != StorageAction.MoveSlot)
        {
            return false;
        }

        Requested.Invoke(from, slots[from].InstanceId, to, slots[to]?.InstanceId);
        return true;
    }
}
