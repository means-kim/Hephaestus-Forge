using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class ShopBinder : MonoBehaviour
{
    [SerializeField] private ShopPopupView _popup;
    [SerializeField] private ShopMiniView[] _slots;
    private Action<long> _displayed;

    public void Initialize(OpenShopUseCase open, GetShopViewUseCase view, RefreshShopUseCase refresh,
        PurchaseRelicUseCase purchase, ToggleShopLockUseCase toggle, LeaveRunUseCase leave,
        CheckLastChanceUseCase lastChance, PlayCodexEventsUseCase codex, TutorialUseCase tutorial,
        Func<string, Sprite> sprite, Func<string, RelicGradeDto> grade, Action<long> displayed,
        Func<ShopResponseDto, UniTask> acquire, Func<SynergyChangeDto, UniTask> completeSynergy)
    {
        if (_displayed != null)
        {
            throw new InvalidOperationException("이미 연결된 상점입니다.");
        }
        _displayed = displayed ?? throw new ArgumentNullException(nameof(displayed));
        _popup.SharedCancel = true;
        _popup.Tutorial = tutorial;
        _popup.BindMini(_slots, sprite, grade);
        _popup.Bind(open, view, refresh, purchase, toggle, leave, lastChance);
        _popup.Displayed += _displayed;
        _popup.Effects.Acquire = result =>
        {
            tutorial.Purchased(result, TutorialTrigger.None);
            return acquire(result);
        };
        _popup.Effects.CompleteSynergy = completeSynergy;
        _popup.Effects.CompleteCodex = codex.ExecuteAsync;
    }

    public void UpdateContext(int highest, int combo) => _popup.UpdateContext(highest, combo);

    public bool TryDismiss() => _displayed != null && _popup.TryDismiss();

    internal void CancelPendingInput()
    {
        if (_displayed != null && _popup != null)
        {
            _popup.CancelPendingInput();
        }
    }

    private void OnDestroy()
    {
        if (_displayed == null || _popup == null)
        {
            return;
        }
        _popup.Displayed -= _displayed;
        var effects = _popup.Effects;
        if (effects != null)
        {
            effects.CancelPurchase();
            effects.Acquire = null;
            effects.CompleteSynergy = null;
            effects.CompleteCodex = null;
        }
    }
}
