using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class StorageSlotBarView : MonoBehaviour
{
    // 막대 안내는 한 줄 높이라서 두 줄로 넘어가지 않게 짧게 쓴다.
    private const string StoreBlocked = "최초 지급 단계보다 높은 장비만 보관할 수 있습니다.";
    [SerializeField] private AudioClip _panelOpenSound;
    [SerializeField] private AudioClip _chestCloseSound;
    [SerializeField] private AudioClip _storeSound;
    [SerializeField] private AudioClip _returnSound;
    [SerializeField] private AudioClip _glintSound;
    private readonly ContentSoundPlayer _sounds = new();
    [SerializeField] private StorageEffectView _effects;
    [SerializeField] private StorageSlotView[] _slots;
    [SerializeField] private Button _storeButton;
    [SerializeField] private Button _detailButton;
    [SerializeField] private StorageDetailPopup _detail;
    [SerializeField] private StorageFullPopup _full;
    [SerializeField] private StorageSwapConfirmPopup _swapPopup;
    [SerializeField] private SellConfirmPopup _salePopup;
    [SerializeField] private TMP_Text _notice;
    [SerializeField] private InputActionReference _toggle;
    [SerializeField] private InputActionReference _cancel;
    [SerializeField] private InputActionReference[] _shortcuts;

    private ResolveStorageInputUseCase _input;
    private StoreEquipmentUseCase _store;
    private SwapEquipmentUseCase _swap;
    private MoveStorageSlotUseCase _move;
    private SellAndStoreUseCase _combined;
    private SellStoredEquipmentUseCase _sell;
    private BulkSellUseCase _bulk;
    private Func<string, Sprite> _sprite;
    private Func<int> _combo;
    private IDisposable _pause;
    private IDisposable _dragPause;
    private IDisposable _dragInput;
    private Action _restoreDragImage;
    private StorageSlots _dragSnapshot;
    private DragPoint _dragSource;
    private int _dragIndex;
    private bool _confirmingSale;
    private int _selected = -1;
    private bool _selecting;
    private bool _busy;
    // 상세·만석 창이 하단 안내를 가리므로 거절 사유를 창 안에도 표시한다.
    private string _message;

    public bool Ready => _input?.Ready == true;
    internal bool CanPress => Ready && Available;
    internal int InputVersion { get; private set; }
    internal bool SharedCancel { get; set; }
    internal TutorialUseCase Tutorial { private get; set; }
    internal event Action Opened;
    // 유물 관리나 확률 상세처럼 보관함이 모르는 창이 떠 있는지 묻는다.
    internal Func<bool> IsOtherPopupOpen { private get; set; }

    // 다른 창 위에 교체 확인이나 상세창을 겹쳐 열지 않는다. 이미 연 보관함 창의 조작은 받는다.
    private bool AcceptsKey => _pause != null || IsOtherPopupOpen?.Invoke() != true;

    internal bool TryDismiss()
    {
        if (!BlocksGameplay)
        {
            return false;
        }
        Cancel();
        return true;
    }

    public bool BlocksGameplay => _busy || HasInteraction;

    public StorageConfigDto Config => _input.Config;

    private bool HasInteraction => _pause != null || _dragPause != null;

    // 버튼 리스너는 컴포넌트를 꺼도 호출될 수 있다.
    private bool AcceptsInput => enabled && Tutorial?.AllowsOtherInput != false;

    private bool Available => AcceptsInput && RequestAvailable;

    private bool RequestAvailable => !BlocksRequest && _input.Available;

    private bool BlocksRequest => _busy || _dragPause != null;

    public void Initialize(ResolveStorageInputUseCase input, StoreEquipmentUseCase store, SwapEquipmentUseCase swap,
        MoveStorageSlotUseCase move, SellAndStoreUseCase combined, SellStoredEquipmentUseCase sell,
        BulkSellUseCase bulk, Func<string, Sprite> sprite, Func<int> combo)
    {
        _input = input;
        _store = store;
        _swap = swap;
        _move = move;
        _combined = combined;
        _sell = sell;
        _bulk = bulk;
        _sprite = sprite;
        _combo = combo;
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Initialize(i, ClickSlot);
        }

        _detail.Initialize(Select, SelectAll, () => SellAsync().Forget(), SwapSelected, Cancel, () => Available);
        _full.Initialize(ClickSlot, SwapSelected, () => SellAndStoreAsync().Forget(), Cancel, () => Available);
        _swapPopup.Initialize();
        _storeButton.onClick.AddListener(Store);
        StoragePressGuard.Bind(_storeButton, () => Available && !BlocksGameplay);
        _detailButton.onClick.AddListener(Toggle);
        if (isActiveAndEnabled)
        {
            OnEnable();
        }
    }

    public bool BeginDrag(DragPoint point, int index, Action restoreImage)
    {
        if (!CanPress || BlocksGameplay)
        {
            return false;
        }

        StorageSlots slots = _input.View.Slots;
        if (!DragDropResolver.CanStart(slots, point, index))
        {
            if (point == DragPoint.ActiveEquipment)
            {
                _notice.text = StoreBlocked;
            }
            return false;
        }

        _dragSource = point;
        _dragIndex = index;
        _dragSnapshot = slots;
        _restoreDragImage = restoreImage;
        _dragPause = _input.Pause();
        _dragInput = _input.LockDragInput();
        Render();
        return true;
    }

    public async UniTask<bool> DropAsync(DragPoint start, int from, DragPoint end, int to)
    {
        if (_dragSnapshot == null || _dragInput == null || _dragSource != start || _dragIndex != from)
        {
            return false;
        }

        if (!_input.Ready || _dragSnapshot.Active != _input.View.Slots.Active)
        {
            return false;
        }

        StorageAction action = _input.Drop(start, from, end, to);
        if (action == StorageAction.ShowUnavailable)
        {
            _notice.text = "현재 장비를 보관할 수 없어 교체할 수 없습니다.";
            return false;
        }
        if (action == StorageAction.ReturnToOrigin)
        {
            return false;
        }

        // 드래그 잠금만 풀고 다른 요청이 시작되었으면 드롭을 취소한다.
        ReleaseDragInput();
        if (!_input.Available)
        {
            return false;
        }

        if (action == StorageAction.MoveSlot)
        {
            var drag = _dragSnapshot;
            _busy = true;
            try
            {
                var response = await _move.ExecuteAsync(from, to, PlayAsync);
                Report(response);
                return response?.Success == true;
            }
            finally
            {
                _busy = false;
                // 성공·재동기화 때는 Changed가 이미 드래그를 정리했다. 거절 시 복귀가 끝날 때까지 잠근다.
                if (_dragSnapshot == drag)
                {
                    _dragInput = _input.LockDragInput();
                }
            }
        }

        ExecuteAsync(action, end == DragPoint.Anvil ? from : to).Forget();
        return true;
    }

    public void EndDrag()
    {
        ClearDrag();
        Render();
    }

    private void ReleaseDragInput()
    {
        _dragInput?.Dispose();
        _dragInput = null;
    }

    // 장비가 복원되면 포인터 종료 이벤트가 오지 않아도 드래그와 정지를 함께 해제한다.
    private void ClearDrag()
    {
        _dragSnapshot = null;
        ReleaseDragInput();
        _dragPause?.Dispose();
        _dragPause = null;
        Action restore = _restoreDragImage;
        _restoreDragImage = null;
        restore?.Invoke();
    }

    private void Store()
    {
        if (!Available || BlocksGameplay)
        {
            return;
        }

        StorageAction action = _input.Store();
        if (action == StorageAction.EnterSlotSelection || action == StorageAction.OpenFullManagement)
        {
            _pause = _input.Pause();
            _message = null;
            _selecting = action == StorageAction.EnterSlotSelection;
            _full.gameObject.SetActive(!_selecting);
            Opened?.Invoke();
            ShowGuide();
            Render();
            return;
        }

        ExecuteAsync(action, _input.View.Slots.FirstEmpty ?? -1).Forget();
    }

    private void ClickSlot(int index)
    {
        if (!Available || _detail.gameObject.activeSelf)
        {
            return;
        }

        if (_full.gameObject.activeSelf)
        {
            _message = null;
            ShowGuide();
            _selected = _selected == index ? -1 : index;
            Render();
            return;
        }

        StorageAction action = _input.Shortcut(index + 1);
        if (!_selecting || action == StorageAction.Store)
        {
            ExecuteAsync(action, index).Forget();
        }
    }

    private void Toggle()
    {
        if (!Available)
        {
            return;
        }

        if (_pause != null)
        {
            Cancel();
            return;
        }

        _pause = _input.Pause();
        _message = null;
        _detail.gameObject.SetActive(true);
        _sounds.Play(this, _panelOpenSound);
        Opened?.Invoke();
        Render();
    }

    private void Select(int index)
    {
        if (!Available)
        {
            return;
        }

        EquipmentInstance item = _input.View.Slots[index];
        if (item == null)
        {
            return;
        }

        _message = null;
        if (item.CurrentLevel == 99)
        {
            _bulk.Clear();
            _selected = _selected == index ? -1 : index;
        }
        else
        {
            _bulk.Toggle(item.InstanceId);
            _selected = _bulk.SelectedIds.Count == 1 ? FindSelected() : -1;
        }

        Render();
    }

    private int FindSelected()
    {
        StorageSlots slots = _input.View.Slots;
        return Enumerable.Range(0, 5).First(i => slots[i]?.InstanceId == _bulk.SelectedIds[0]);
    }

    private void SelectAll()
    {
        if (!Available)
        {
            return;
        }

        _message = null;
        // 이미 모두 골랐으면 체크 상자처럼 선택을 푼다.
        bool all = StorageDetailPopup.IsAllSelected(_input.View.Slots, _bulk.SelectedIds);
        _bulk.Clear();
        if (!all)
        {
            foreach (Guid id in _input.View.Slots.BulkCandidates)
            {
                _bulk.Toggle(id);
            }
        }

        _selected = _bulk.SelectedIds.Count == 1 ? FindSelected() : -1;
        Render();
    }

    private void SwapSelected()
    {
        if (Available && _selected >= 0)
        {
            ExecuteAsync(StorageAction.ConfirmSwap, _selected).Forget();
        }
    }

    private async UniTask ExecuteAsync(StorageAction action, int index)
    {
        BeginRequest();
        try
        {
            RpcResponseDto<StorageResponseDto> response;
            switch (action)
            {
                case StorageAction.Store:
                    response = await _store.ExecuteAsync(index, PlayAsync);
                    break;
                case StorageAction.ConfirmSwap:
                    response = await _swap.ExecuteAsync(index,
                        view => _swapPopup.ConfirmAsync(view, index, _combo(), _sprite), PlayAsync);
                    break;
                default:
                    _message = _notice.text = StoreBlocked;
                    return;
            }

            Report(response);
        }
        finally
        {
            EndRequest();
        }
    }

    private async UniTask SellAndStoreAsync()
    {
        if (!Available || _selected < 0)
        {
            return;
        }

        BeginRequest();
        StorageSlotView cleared = null;
        void Clear(StorageResponseDto result)
        {
            cleared = _slots[result.SlotIndex];
            if (cleared != null)
            {
                cleared.SetArriving(true);
            }
        }
        try
        {
            Report(await _combined.ExecuteAsync(_selected, ConfirmSaleAsync, PlayAsync, Clear));
        }
        finally
        {
            // 연출이 생략되거나 중단돼도 칸을 비운 채로 두지 않는다.
            if (cleared != null)
            {
                cleared.SetArriving(false);
            }
            EndRequest();
        }
    }

    private async UniTask SellAsync()
    {
        if (!Available)
        {
            return;
        }

        BeginRequest();
        try
        {
            UniTask<bool> Confirm(SalePreview sale) => _input.ConfirmStoredSaleAsync(sale, ConfirmSaleAsync);
            var response = _selected >= 0
                ? await _sell.ExecuteAsync(_input.View.Slots[_selected].InstanceId, Confirm)
                : await _bulk.ExecuteAsync(Confirm);
            Report(response);
        }
        finally
        {
            EndRequest();
        }
    }

    private void Report<T>(RpcResponseDto<T> response)
    {
        if (this != null && isActiveAndEnabled && _notice != null && response?.Success == false)
        {
            _message = _notice.text = response.Message;
        }
    }

    private void BeginRequest()
    {
        _busy = true;
        _message = null;
        ShowGuide();
        AcceptPointer(_full, false);
        AcceptPointer(_detail, false);
    }

    // 취소·거절 뒤 선택은 유지하고 안내와 예상 보상만 현재 상태로 다시 그린다.
    private void EndRequest()
    {
        _busy = false;
        if (this == null)
        {
            return;
        }
        AcceptPointer(_full, true);
        AcceptPointer(_detail, true);
        RefreshCapacity();
        Render();
    }

    private void ShowGuide()
    {
        if (_notice == null)
        {
            return;
        }
        bool managing = _full != null && _full.gameObject.activeSelf;
        _notice.text = managing ? "교체하거나 판매할 장비를 선택하세요." : _selecting ? "빈 슬롯을 선택하세요. (1~5 선택 · Esc 취소)" : "";
    }

    // 처리 중 누른 버튼을 잠금 해제 뒤에 놓아도 클릭되지 않게 뒤쪽 배경이 포인터를 받는다.
    private static void AcceptPointer(Component popup, bool accept)
    {
        if (popup == null || popup.transform.childCount == 0)
        {
            return;
        }
        GameObject surface = popup.transform.GetChild(0).gameObject;
        if (!surface.TryGetComponent(out CanvasGroup group))
        {
            group = surface.AddComponent<CanvasGroup>();
        }
        group.blocksRaycasts = accept;
    }

    public static float ImpactTime(string action, float duration)
    {
        if (action == "move")
        {
            return duration;
        }
        return Math.Min(duration, action == "swap" ? 0.20f : 0.15f);
    }

    // 목표 도달로 자동 보관된 장비도 수동 보관과 같은 연출로 슬롯에 넣는다. 장비 상태를 반영한 뒤 부른다.
    internal UniTask PlayAutoStoredAsync(EnhanceAutoActionDto action)
    {
        if (!Ready || action?.Type != "stored")
        {
            return UniTask.CompletedTask;
        }
        if (action.SlotIndex is not (>= 0 and < 5) || !action.StoredEquipmentId.HasValue)
        {
            return UniTask.CompletedTask;
        }
        return PlayAsync(new StorageResponseDto
        {
            Action = "store",
            SlotIndex = action.SlotIndex.Value,
            StoredEquipmentId = action.StoredEquipmentId.Value
        });
    }

    private UniTask PlayAsync(StorageResponseDto result)
    {
        if (this == null || !isActiveAndEnabled)
        {
            return UniTask.CompletedTask;
        }
        bool swap = result.Action == "swap";
        float duration = swap ? Config.SwapDuration : Config.StoreDuration;
        var slot = _slots[result.SlotIndex];
        if (slot == null)
        {
            return UniTask.CompletedTask;
        }
        bool move = result.Action == "move";
        var sound = move ? _glintSound : swap ? _returnSound : _storeSound;
        float impact = ImpactTime(result.Action, duration);
        if (_effects == null || move)
        {
            return slot.PlayAsync(duration, impact, () => _sounds.Play(this, sound));
        }
        var view = _input.View;
        var item = view.Items[result.SlotIndex];
        if (item == null || item.InstanceId != result.StoredEquipmentId)
        {
            return UniTask.CompletedTask;
        }
        ColorUtility.TryParseHtmlString(item.GradeColorHex, out Color grade);
        return UniTask.WhenAll(slot.PlayAsync(duration, impact, () => _sounds.Play(this, sound), bounce: !swap, glow: !swap),
            _effects.PlayAsync(slot, _sprite(item.AssetKey), swap, duration, grade));
    }

    private async UniTask<bool> ConfirmSaleAsync(SalePreview preview)
    {
        _confirmingSale = true;
        try
        {
            return await _salePopup.ConfirmAsync(preview);
        }
        finally
        {
            _confirmingSale = false;
        }
    }

    // 탭 이탈 시 미확정 입력만 취소하고 기존 메뉴와 전송한 거래는 유지한다.
    internal void CancelPendingInput()
    {
        CancelConfirmation();
        if (_dragInput != null && !_busy)
        {
            EndDrag();
        }
    }

    private void CancelConfirmation()
    {
        if (_swapPopup != null)
        {
            _swapPopup.Cancel();
        }
        if (_confirmingSale && _salePopup != null)
        {
            // 공용 판매 확인창은 비활성화되면 취소로 응답한다.
            _salePopup.gameObject.SetActive(false);
        }
    }

    private void Cancel()
    {
        if (_busy)
        {
            CancelConfirmation();
            return;
        }

        if (_detail != null && _detail.gameObject.activeSelf)
        {
            _sounds.Play(this, _chestCloseSound);
        }
        ResetView();
    }

    private void ResetView() => ResetContent(true);

    private void ResetContent(bool redraw)
    {
        InputVersion++;
        foreach (var slot in _slots)
        {
            if (slot != null)
            {
                slot.StopBounce();
                // 입력이 막혀 막대가 꺼지면 다시 그리지 않으므로 이전 강조를 직접 지운다.
                slot.ClearHighlight();
            }
        }
        if (_effects != null)
        {
            _effects.Stop();
        }
        ClearDrag();
        CancelConfirmation();
        _selected = -1;
        _selecting = false;
        _message = null;
        _bulk.Clear();
        _pause?.Dispose();
        _pause = null;
        if (_detail != null)
        {
            _detail.gameObject.SetActive(false);
        }
        if (_full != null)
        {
            _full.gameObject.SetActive(false);
        }
        if (_notice != null)
        {
            _notice.text = "";
        }
        if (redraw && isActiveAndEnabled)
        {
            Render();
        }
    }

    private void RefreshCapacity()
    {
        if (this != null && _effects != null && Ready)
        {
            _effects.ShowCapacity(_input.View.Slots.EmptyCount);
        }
    }

    private void Render()
    {
        if (!isActiveAndEnabled || !Ready)
        {
            return;
        }

        StorageViewModel view = _input.View;
        if (_effects != null && !_busy)
        {
            _effects.ShowCapacity(view.Slots.EmptyCount);
        }
        for (int i = 0; i < _slots.Length; i++)
        {
            bool highlight = _selected == i || (_selecting && view.Items[i] == null);
            highlight |= IsBulkSelected(view.Items[i]);
            highlight |= _dragSnapshot != null && DragDropResolver.CanDrop(_dragSnapshot, _dragSource, _dragIndex, i);
            _slots[i].Render(i, view.Items[i], highlight, _sprite, compact: true);
        }

        if (_full.gameObject.activeSelf)
        {
            _full.Message = _message;
            _full.Render(view, _selected, _selected < 0 ? null : _input.Preview(_selected), _sprite);
        }
        if (_detail.gameObject.activeSelf)
        {
            IReadOnlyList<Guid> ids = _selected < 0 ? _bulk.SelectedIds : new[] { view.Items[_selected].InstanceId };
            SalePreview preview = _selected < 0 ? _bulk.GetPreview() : _input.Preview(_selected);
            _detail.Message = _message;
            _detail.Render(view, ids, preview, _sprite);
        }
    }

    // 여러 개를 고르면 _selected가 비므로 일괄 선택도 막대에 표시한다.
    private bool IsBulkSelected(EquipmentDisplay item) => item != null && _bulk.SelectedIds.Contains(item.InstanceId);

    private void Shortcut(InputAction.CallbackContext context)
    {
        if (isActiveAndEnabled && AcceptsKey)
        {
            for (int i = 0; i < _shortcuts.Length; i++)
            {
                if (_shortcuts[i] != null && _shortcuts[i].action == context.action)
                {
                    ClickSlot(i);
                    break;
                }
            }
        }
    }

    private void ToggleKey(InputAction.CallbackContext context)
    {
        if (AcceptsKey)
        {
            Toggle();
        }
    }

    private void CancelKey(InputAction.CallbackContext context) => Cancel();

    private void Bind(bool attach)
    {
        foreach (InputActionReference key in _shortcuts)
        {
            if (key == null || key.action == null)
            {
                continue;
            }
            key.action.performed -= Shortcut;
            if (attach)
            {
                key.action.performed += Shortcut;
            }
        }

        if (!SharedCancel && _cancel != null && _cancel.action != null)
        {
            _cancel.action.performed -= CancelKey;
            if (attach)
            {
                _cancel.action.performed += CancelKey;
            }
        }
        if (_toggle == null || _toggle.action == null)
        {
            return;
        }
        _toggle.action.performed -= ToggleKey;
        if (attach)
        {
            _toggle.action.performed += ToggleKey;
        }
    }

    private void OnDisable()
    {
        _sounds.Stop();
        if (_input != null)
        {
            Bind(false);
            _input.Changed -= ResetView;
            ResetContent(false);
        }
    }

    private void OnEnable()
    {
        if (_input != null)
        {
            _input.Changed -= ResetView;
            _input.Changed += ResetView;
            Bind(true);
            ResetView();
        }
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.Changed -= ResetView;
        }
    }
}
