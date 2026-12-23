using System;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Triggers;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 항상 활성인 상점 버튼 쪽에 붙이고 팝업 루트만 켜고 끈다.
public class ShopPopupView : MonoBehaviour
{
    [SerializeField] private GameObject _popup;
    [SerializeField] private GameObject _newBadge;
    [SerializeField] private ShopCardView[] _cards;
    [SerializeField] private ShopReplaceView _replace;
    [SerializeField] private ShopEffectView _effects;
    [SerializeField] private TMP_Text _probability;
    [SerializeField] private TMP_Text _cost;
    [SerializeField] private TMP_Text _error;
    [SerializeField] private Button _refresh;
    [SerializeField] private ForgeMusicView _music;
    [SerializeField] private InputActionReference _cancel;
    [SerializeField] private GameObject _warning;
    [SerializeField] private TMP_Text _warningMessage;
    [SerializeField] private Button _proceed;
    [SerializeField] private Button _back;
    private CheckLastChanceUseCase _lastChance;
    private UniTaskCompletionSource<bool> _choice;
    private OpenShopUseCase _open;
    private LeaveRunUseCase _leave;
    private GetShopViewUseCase _view;
    private RefreshShopUseCase _redraw;
    private PurchaseRelicUseCase _buy;
    private ToggleShopLockUseCase _toggle;
    private ShopViewData _data;
    private ShopMiniView[] _mini;
    private ShopNotice _notice = new();
    private int _drawId;
    private bool _needsDraw;
    private bool _popupOpen;
    private int _highest;
    private int _combo;

    public event Action<long> Displayed;
    internal bool SharedCancel { get; set; }
    internal TutorialUseCase Tutorial { private get; set; }
    internal ShopEffectView Effects => _effects;

    public void BindMini(ShopMiniView[] slots, Func<string, Sprite> sprite, Func<string, RelicGradeDto> grade)
    {
        _mini = slots;
        foreach (var slot in slots)
        {
            slot.Bind(this, sprite, grade);
        }
    }

    public void Bind(OpenShopUseCase open, GetShopViewUseCase view, RefreshShopUseCase redraw,
        PurchaseRelicUseCase buy, ToggleShopLockUseCase toggle, LeaveRunUseCase leave, CheckLastChanceUseCase lastChance)
    {
        BindLifetime(open, leave);
        _lastChance = lastChance;
        _warning.SetActive(false);
        _proceed.onClick.AddListener(() => _choice?.TrySetResult(true));
        _back.onClick.AddListener(() => _choice?.TrySetResult(false));
        _view = view;
        _redraw = redraw;
        _buy = buy;
        _toggle = toggle;
        _view.Changed += Redraw;
        _view.RefundChanged += Redraw;
        if (!SharedCancel)
        {
            _cancel.action.performed += Cancel;
        }
        _refresh.onClick.AddListener(() => RefreshAsync().Forget());
        _effects.BindCards(_cards, _popup.transform, _probability.font);
        for (int i = 0; i < _cards.Length; ++i)
        {
            int slot = i;
            _cards[i].Bind(() => Select(slot), () => ToggleAsync(slot).Forget(), () => NotifyShortage(slot));
        }
        ShopShortageView.Bind(_refresh, () => NotifyShortage(null));

        _popup.SetActive(false);
        _replace.gameObject.SetActive(false);
    }

    private void BindLifetime(OpenShopUseCase open, LeaveRunUseCase leave)
    {
        _open = open;
        _leave = leave;
        _leave.Left += Leave;
    }

    public void UpdateContext(int highest, int combo)
    {
        _highest = highest;
        _combo = combo;
        Redraw();
    }

    // 상점 버튼과 축소 슬롯 공통 진입점
    public void Open()
    {
        if (!isActiveAndEnabled || Tutorial?.AllowsOtherInput == false)
        {
            return;
        }
        OpenAsync().Forget();
    }

    // 닫기, 바깥 클릭, UI/Cancel 공통 진입점
    public void Close()
    {
        CloseAsync().Forget();
    }

    private void Cancel(InputAction.CallbackContext context) => TryDismiss();

    internal void CancelWarning()
    {
        _open?.CancelApproval();
        _choice?.TrySetResult(false);
    }

    internal bool TryDismiss()
    {
        if (!_popup.activeSelf)
        {
            return false;
        }
        Close();
        return true;
    }

    private async UniTask OpenAsync()
    {
        if (_data == null || !await _open.ExecuteAsync(true))
        {
            return;
        }

        ShowPopup();
        _error.text = "";
        await DrawAsync();
    }

    private async UniTask CloseAsync()
    {
        if (_choice != null || !_open.CanInteract)
        {
            CancelWarning();
            return;
        }

        if (_replace.gameObject.activeSelf)
        {
            _replace.gameObject.SetActive(false);
            return;
        }

        if (await _open.ExecuteAsync(false))
        {
            HidePopup();
        }
    }

    private void ShowPopup()
    {
        _popupOpen = true;
        if (_music != null)
        {
            _music.SetShopOpen(true);
        }
        _popup.SetActive(true);
        if (_popup.activeInHierarchy)
        {
            WatchPopupAsync().Forget();
        }
        if (_effects != null)
        {
            _effects.PlayOpen();
        }
    }

    // 팝업만 꺼지면 상점 버튼과 연출 컴포넌트는 계속 활성 상태다.
    private async UniTask WatchPopupAsync()
    {
        await _popup.GetAsyncDisableTrigger().OnDisableAsync();
        // 일반 닫기는 먼저 _popupOpen을 내린다. 루트 비활성화는 OnDisable에서 처리한다.
        if (this == null || !_popupOpen)
        {
            return;
        }
        if (isActiveAndEnabled)
        {
            ResetPopup();
        }
    }

    private void HidePopup()
    {
        if (!_popupOpen)
        {
            return;
        }

        _popupOpen = false;
        if (_music != null)
        {
            _music.SetShopOpen(false);
        }

        if (_replace != null)
        {
            _replace.gameObject.SetActive(false);
        }

        if (_popup != null && _popup.activeSelf)
        {
            _popup.SetActive(false);
        }
    }

    private void Leave()
    {
        _drawId++;
        _needsDraw = false;
        _data = null;
        _notice = new ShopNotice();
        ResetPopup();
    }

    // 타이틀 복귀는 요청 중에도 발생한다. 일반 닫기의 입력 차단과 교체창 단계를 거치지 않는다.
    private void ResetPopup()
    {
        if (_effects != null)
        {
            _effects.CancelPurchase();
        }
        CancelWarning();
        if (!_popupOpen)
        {
            return;
        }

        HidePopup();
        _open.DetachView();
    }

    private void OnDisable()
    {
        _drawId++;
        ResetPopup();
    }

    private void OnEnable()
    {
        if (_needsDraw)
        {
            Redraw();
        }
    }

    private void Redraw()
    {
        _needsDraw = !isActiveAndEnabled;
        if (_needsDraw)
        {
            return;
        }
        DrawAsync().Forget();
    }

    private async UniTask DrawAsync()
    {
        int draw = ++_drawId;
        var next = await _view.ExecuteAsync(_highest, _combo);
        if (draw != _drawId || this == null || !isActiveAndEnabled)
        {
            return;
        }
        _data = next;
        bool visible = _popup.activeInHierarchy;
        bool displayed = _notice.Draw(next.Version, visible ? next.HasNew : next.HasFreshOffer, visible);
        _replace.gameObject.SetActive(false);
        _newBadge.SetActive(_notice.Badge);
        string cost = next.RefreshLabel;
        string odds = next.ProbabilityLabel;
        string refreshInfo = $"갱신 · {cost}\n첫 새 상품\n{odds}";
        for (int i = 0; i < _cards.Length; ++i)
        {
            _cards[i].Show(_data.Cards[i]);
            _mini?[i].Draw(next.Cards[i], _notice.Badge, _notice.Pulse, refreshInfo);
        }

        _probability.text = $"첫 새 상품 · {odds}";
        _cost.text = cost;
        _refresh.interactable = _data.CanRefresh;
        if (displayed)
        {
            Displayed?.Invoke(_data.Version);
        }
    }

    private void NotifyShortage(int? index)
    {
        if (_data == null || _replace.gameObject.activeSelf)
        {
            return;
        }
        if (!index.HasValue)
        {
            if (!_data.CanRefresh)
            {
                _open.NotifyShortage(_data.Cost);
            }
            return;
        }
        var card = _data.Cards[index.Value];
        if (card.State == ShopPurchaseState.InsufficientEther)
        {
            _open.NotifyShortage(card.Relic.Price);
        }
    }

    private void Select(int index)
    {
        if (!_open.CanInteract || _replace.gameObject.activeSelf)
        {
            return;
        }

        var card = _data.Cards[index];
        long version = _data.Version;
        if (card.State == ShopPurchaseState.ReplaceAvailable)
        {
            _replace.Show(card, _open, target => PurchaseAsync(version, card.Slot, target).Forget());
        }
        else if (card.State == ShopPurchaseState.Available)
        {
            PurchaseAsync(version, card.Slot, null).Forget();
        }
    }

    private async UniTask PurchaseAsync(long version, ShopSlotDto slot, ShopReplacement target)
    {
        int? removed = target?.Move.Removed.SlotIndex;
        if (await _open.ApproveAsync(version,
            () => _lastChance.ForPurchaseAsync(slot.SlotIndex, slot.RelicId, removed), ConfirmLossAsync))
        {
            var card = _data.Cards[slot.SlotIndex];
            bool legendary = card.Relic.Grade == "legendary";
            int cost = card.Relic.Price - (target?.Move.Refund ?? 0);
            ShowResult(await _buy.ExecuteAsync(version, slot, target, result =>
            {
                _open.ShowRefund(result);
                return _effects.PurchaseAsync(result, legendary && result.RelicId == slot.RelicId);
            }), cost);
        }
    }

    private async UniTask RefreshAsync()
    {
        if (_replace.gameObject.activeSelf || !_data.CanRefresh)
        {
            return;
        }

        long version = _data.Version;
        if (await _open.ApproveAsync(version, _lastChance.ForRefreshAsync, ConfirmLossAsync))
        {
            int cost = _data.Cost;
            ShowResult(await _redraw.ExecuteAsync(version, r => _effects.RefreshAsync(_view.Config, r)), cost);
        }
    }

    private async UniTask<bool> ConfirmLossAsync()
    {
        _choice = new UniTaskCompletionSource<bool>();
        try
        {
            _warningMessage.text = "강화할 방법이 모두 사라질 수 있습니다. 계속하시겠습니까?";
            _warning.SetActive(true);
            if (!_warning.activeInHierarchy)
            {
                return false;
            }
            // 경고만 숨겨지면 상시 활성인 상점의 OnDisable은 호출되지 않는다.
            var hidden = _warning.GetAsyncDisableTrigger().OnDisableAsync();
            var (answered, approved) = await UniTask.WhenAny(_choice.Task, hidden);
            return answered && approved;
        }
        finally
        {
            _choice = null;
            if (_warning != null && _warning.activeSelf)
            {
                _warning.SetActive(false);
            }
        }
    }

    private async UniTask ToggleAsync(int index)
    {
        if (!_replace.gameObject.activeSelf)
        {
            var slot = _data.Cards[index].Slot;
            bool wasLocked = slot.IsLocked;
            ShowResult(await _toggle.ExecuteAsync(_data.Version, slot, _ =>
            {
                // 성공 콜백은 상태와 카드가 반영된 뒤 호출된다. 자동 해제된 다른 칸은 세지 않는다.
                if (this != null && _effects != null && _data != null)
                {
                    var current = _data.Cards[index].Slot;
                    if (current.RelicId == slot.RelicId && current.IsLocked != wasLocked)
                    {
                        _effects.PlayLock(current.IsLocked);
                    }
                }
                return UniTask.CompletedTask;
            }));
        }
    }

    private void ShowResult(RpcResponseDto<ShopResponseDto> response, int cost = 0)
    {
        if (this != null && response?.ErrorCode == RpcErrorCode.InsufficientEther)
        {
            _open.NotifyShortage(cost);
        }
        if (this != null && _error != null && response != null)
        {
            _error.text = response.Success ? "" : response.Message;
        }
    }

    private void OnDestroy()
    {
        if (_leave != null)
        {
            _leave.Left -= Leave;
        }

        ResetPopup();
        if (_view != null)
        {
            _view.Changed -= Redraw;
            _view.RefundChanged -= Redraw;
            if (!SharedCancel && _cancel != null && _cancel.action != null)
            {
                _cancel.action.performed -= Cancel;
            }
        }
    }
}
