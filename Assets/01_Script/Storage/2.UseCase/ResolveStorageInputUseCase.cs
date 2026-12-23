using System;
using Cysharp.Threading.Tasks;

public class ResolveStorageInputUseCase
{
    private readonly StorageManager _storage;

    public ResolveStorageInputUseCase(StorageManager storage)
    {
        _storage = storage;
    }

    public event Action Changed
    {
        add => _storage.Changed += value;
        remove => _storage.Changed -= value;
    }

    public bool Ready => _storage.Ready;

    public bool Available => Ready && _storage.Available;

    public StorageViewModel View => _storage.View;

    public StorageConfigDto Config => _storage.Config;

    public IDisposable Pause() => _storage.Pause();

    public IDisposable LockDragInput() => _storage.LockDragInput();

    public SalePreview Preview(int index) => _storage.Preview(index);

    public UniTask<bool> ConfirmStoredSaleAsync(SalePreview sale, Func<SalePreview, UniTask<bool>> confirm)
    {
        return _storage.ConfirmStoredSaleAsync(sale, confirm);
    }

    public StorageAction Store() => StoreButtonPolicy.Resolve(_storage.Slots);

    public StorageAction Shortcut(int number) => StoreButtonPolicy.Shortcut(_storage.Slots, number);

    public StorageAction Drop(DragPoint start, int from, DragPoint end, int to)
    {
        return DragDropResolver.Resolve(_storage.Slots, start, from, end, to);
    }
}
