using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class StorageBinder : MonoBehaviour
{
    [SerializeField] private StorageSlotBarView _bar;
    private TutorialUseCase _tutorial;

    public bool BlocksGameplay => _tutorial != null && _bar.BlocksGameplay;

    public void Initialize(ResolveStorageInputUseCase input, StoreEquipmentUseCase store, SwapEquipmentUseCase swap,
        MoveStorageSlotUseCase move, SellAndStoreUseCase combined, SellStoredEquipmentUseCase sell,
        BulkSellUseCase bulk, TutorialUseCase tutorial, Func<string, Sprite> sprite, Func<int> combo)
    {
        if (_tutorial != null)
        {
            throw new InvalidOperationException("이미 연결된 보관함입니다.");
        }
        _tutorial = tutorial ?? throw new ArgumentNullException(nameof(tutorial));
        _bar.SharedCancel = true;
        _bar.Tutorial = tutorial;
        _bar.Initialize(input, store, swap, move, combined, sell, bulk, sprite, combo);
        _bar.Opened += Opened;
    }

    public Func<bool> IsOtherPopupOpen
    {
        set => _bar.IsOtherPopupOpen = value;
    }

    public bool TryDismiss() => BlocksGameplay && _bar.TryDismiss();

    internal void CancelPendingInput()
    {
        if (BlocksGameplay)
        {
            _bar.CancelPendingInput();
        }
    }

    // 강화 결과 공개 때 부른다. 새 장비 낙하는 강화 쪽이 재생한다.
    public UniTask PlayAutoStoredAsync(EnhanceAutoActionDto action) => _bar.PlayAutoStoredAsync(action);

    private void Opened() => _tutorial.Notify(TutorialTrigger.Storage);

    private void OnDestroy()
    {
        if (_bar != null)
        {
            _bar.Opened -= Opened;
        }
    }
}
