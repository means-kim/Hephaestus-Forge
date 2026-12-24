using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RelicBarView : MonoBehaviour
{
    private const string EmptySlot = "빈 슬롯입니다. 유물을 이곳으로 끌어 놓으세요.";

    [SerializeField] private RelicAssetCatalog _catalog;
    [SerializeField] private Image _ghostIcon;
    [SerializeField] private RectTransform _slots;
    [SerializeField] private GameObject _popup;
    [SerializeField] private TMP_Text _detail;
    [SerializeField] private TMP_Text _summary;
    [SerializeField] private TMP_Text _tooltip;
    [SerializeField] private TMP_Text _ghost;
    [SerializeField] private Button _manage;
    [SerializeField] private Button _close;
    [SerializeField] private Button _closeIcon;
    [SerializeField] private RectTransform _panelSlots;
    [SerializeField] private TMP_Text _detailName;
    [SerializeField] private TMP_Text _equipped;
    [SerializeField] private RectTransform _selection;
    [SerializeField] private RectTransform _previewArea;
    [SerializeField] private Button _moveButton;
    [SerializeField] private TMP_Text _moveLabel;
    [SerializeField] private RelicPanelPages _pages;
    [SerializeField] private RectTransform _tutorialTarget;
    [SerializeField] private Button _help;
    [SerializeField] private Button _panelHelp;

    private RequestStatusManager _status;
    private Func<int, int, UniTask<RpcResponseDto<MoveRelicResponseDto>>> _move;
    private Func<int, int, int, UniTask<RelicMovePreview>> _preview;
    private Func<int, UniTask<RelicStatSummary>> _readSummary;
    private InputAction _open;
    private Func<string, RelicDto> _definition;
    private Func<string, RelicGradeDto> _grade;
    private Func<string, string> _synergy;
    private RelicStatSummary _state;
    private PointerEventData _pointer;
    private int _from;
    private int _selected;
    private int _combo;
    private bool _pending;
    private bool _moving;
    private bool _layoutChanged;
    private Vector2[] _panelOrigins;
    private (Vector2 Position, Vector2 Size, Vector2 Text)? _hintOrigin;
    private bool? _hoverAvailable;
    private int _layoutVersion;
    private int _purchaseVersion;
    private int _previewVersion;
    private RelicSlotView[] _views;
    private RelicSlotView[] _panelViews;

    private RelicSlotView[] Views
    {
        get
        {
            // 파괴된 슬롯은 Index에서 transform을 읽기 전에 제외한다.
            if (_views == null || Array.Exists(_views, slot => slot == null))
            {
                _views = _slots.GetComponentsInChildren<RelicSlotView>(true);
            }
            return _views;
        }
    }

    // 관리창의 큰 칸은 같은 배치를 한 번 더 보여 주고 드래그와 클릭을 함께 받는다.
    private RelicSlotView[] PanelViews => _panelViews ??= _panelSlots.GetComponentsInChildren<RelicSlotView>(true);

    public event Action<bool> PopupChanged;
    internal event Action RelatedTooltipChanged;
    internal event Action SelectionChanged;
    public Func<bool> IsManagementBlocked { get; set; }

    public bool IsOpen => _popup.activeSelf;
    internal UserRelicDto[] Slots => _state?.Slots ?? Array.Empty<UserRelicDto>();
    internal string SelectedRelicId => Slots.FirstOrDefault(slot => slot.SlotIndex == _selected)?.RelicId;
    public bool CanToggleManagement => CanInteract && (IsOpen || CanOpenManagement);
    private bool CanOpenManagement => _pointer == null && IsManagementBlocked?.Invoke() != true;
    private bool Locked => _status == null || _status.IsInputLocked;
    private bool Blocked => Locked || _pending;
    private bool CanInteract => isActiveAndEnabled && HasState;
    private bool HasState => !Blocked && _state != null;
    private bool Previewing => _pointer != null || _moving;

    public void Initialize(RequestStatusManager status, MoveRelicUseCase move, GetRelicMovePreviewUseCase preview,
        GetRelicSummaryUseCase summary, InputAction open, Func<string, RelicDto> definition,
        Func<string, RelicGradeDto> grade, Func<string, string> synergy)
    {
        if (_status != null)
        {
            CancelPlayback();
            _state = null;
        }

        _status = status;
        _move = move.ExecuteAsync;
        _preview = preview.ExecuteAsync;
        _readSummary = summary.ExecuteAsync;
        _open = open;
        _definition = definition;
        _grade = grade;
        _synergy = synergy;
    }

    private void Awake()
    {
        _manage.onClick.AddListener(Toggle);
        _close.onClick.AddListener(Toggle);
        _closeIcon.onClick.AddListener(Toggle);
        _moveButton.onClick.AddListener(ToggleMove);
        // 관리창이 바의 도움말 버튼을 덮으므로 창 안의 버튼이 같은 도움말을 연다.
        _panelHelp.onClick.AddListener(() => _help.onClick.Invoke());
    }

    private void OnRectTransformDimensionsChange() => _layoutChanged = true;

    private void ApplyLayoutChange()
    {
        if (!_layoutChanged)
        {
            return;
        }
        _layoutChanged = false;
        CancelDrag(_pointer);
        if (_popup != null && IsOpen)
        {
            FitManagement();
        }
    }

    private void FitManagement()
    {
        // 차단막은 그대로 두고 중앙 기준의 두 패널을 원래 간격과 같은 비율로 줄인다.
        var modal = (RectTransform)_popup.transform;
        Vector2 size = modal.rect.size;
        if (size.x <= 0 || size.y <= 0)
        {
            return;
        }
        _panelOrigins ??= modal.Cast<RectTransform>().Select(panel => panel.anchoredPosition).ToArray();
        float fit = 1f;
        for (int i = 0; i < modal.childCount; i++)
        {
            var panel = (RectTransform)modal.GetChild(i);
            Vector2 origin = _panelOrigins[i];
            fit = Mathf.Min(fit, size.x / (2f * Mathf.Abs(origin.x) + panel.rect.width));
            fit = Mathf.Min(fit, size.y / (2f * Mathf.Abs(origin.y) + panel.rect.height));
        }
        for (int i = 0; i < modal.childCount; i++)
        {
            var panel = (RectTransform)modal.GetChild(i);
            panel.anchoredPosition = _panelOrigins[i] * fit;
            panel.localScale = Vector3.one * fit;
        }
        PlaceTutorialTarget(_panelSlots);
    }

    // 유물 안내는 지금 보이는 칸을 강조한다. 관리창을 열면 창 안의 칸, 닫으면 화면 위쪽 바다.
    private void PlaceTutorialTarget(RectTransform area)
    {
        // 캔버스 배율이 정해지기 전에는 크기를 환산할 수 없다.
        if (_tutorialTarget.lossyScale.x <= 0)
        {
            return;
        }
        _tutorialTarget.position = area.TransformPoint(area.rect.center);
        _tutorialTarget.sizeDelta = area.rect.size * (area.lossyScale.x / _tutorialTarget.lossyScale.x);
    }

    private void Update()
    {
        ApplyLayoutChange();
        if (!CanInteract)
        {
            _hoverAvailable = null;
            CancelDrag(_pointer);
            CancelMove();
            return;
        }

        if (_pointer == null && _hoverAvailable != CanOpenManagement)
        {
            RefreshSlotTooltip();
        }

        if (_open?.WasPressedThisFrame() == true)
        {
            Toggle();
        }
    }

    private void OnDisable() => CancelPlayback();

    private void CancelPlayback()
    {
        _purchaseVersion++;
        InvalidateLayout();
        TryDismissManagement();
        if (_slots == null)
        {
            return;
        }
        foreach (var slot in Views)
        {
            if (slot.Effects != null)
            {
                slot.Effects.CancelPlayback();
            }
        }
    }

    // 새 배치 또는 화면 전환 뒤에는 이전 요청과 그 finally가 현재 입력을 바꾸지 않는다.
    private void InvalidateLayout()
    {
        _layoutVersion++;
        _pending = false;
        CancelDrag(_pointer);
        CancelMove();
    }

    public async UniTask RefreshAsync(int combo)
    {
        InvalidateLayout();
        int version = _layoutVersion;
        _combo = combo;
        _pending = true;
        try
        {
            await ReadLayoutAsync(version);
        }
        finally
        {
            EndRequest(version);
        }
    }

    private async UniTask ReadLayoutAsync(int version, int? selected = null)
    {
        var state = await _readSummary(_combo);
        if (this == null || version != _layoutVersion)
        {
            return;
        }

        _selected = selected ?? _selected;
        Show(state);
    }

    private void EndRequest(int version)
    {
        if (version == _layoutVersion)
        {
            _pending = false;
        }
    }

    public void Show(RelicStatSummary state)
    {
        InvalidateLayout();
        _state = state;
        foreach (var slot in Views.Concat(PanelViews))
        {
            var item = Item(slot.Index);
            Color color = new Color32(99, 80, 86, 255);
            Sprite icon = null;
            if (item != null)
            {
                var info = _definition(item.RelicId);
                ColorUtility.TryParseHtmlString(_grade(info.Grade).ColorHex, out color);
                icon = Icon(info);
            }

            slot.Show(item, color, item != null && !string.IsNullOrEmpty(_synergy?.Invoke(item.RelicId)), icon);
            slot.ShowLinks(state, null);
        }

        ShowSelection();
        _equipped.text = $"장착 {state.Slots.Length}/{PanelViews.Length}";
        _summary.text = RelicText.Stats(state);
        RefreshSlotTooltip();
    }

    // 잠금 중 받은 배치도 해제 후 다시 표시한다. 정지한 포인터에는 진입 이벤트가 오지 않는다.
    private void RefreshSlotTooltip()
    {
        if (!CanInteract)
        {
            _hoverAvailable = null;
            return;
        }
        _hoverAvailable = CanOpenManagement;
        var hovered = Views.FirstOrDefault(slot => slot.IsHovered);
        if (hovered != null)
        {
            Hover(hovered.Index);
            return;
        }
        if (RelatedTooltipChanged != null)
        {
            HideTooltip();
            RelatedTooltipChanged.Invoke();
        }
    }

    private Sprite Icon(RelicDto info)
    {
        if (_catalog == null)
        {
            return null;
        }

        return _catalog.GetIcon(info.AssetKey, info.RelicId);
    }

    public UniTask AcquireAsync(ShopResponseDto result)
    {
        int version = ++_purchaseVersion;
        if (!isActiveAndEnabled || _slots == null)
        {
            return UniTask.CompletedTask;
        }
        var target = Views.FirstOrDefault(slot => slot != null && slot.Index == result.RelicSlot);
        if (target == null || target.Effects == null)
        {
            return UniTask.CompletedTask;
        }

        var info = _definition(result.RelicId);
        var animation = target.Effects.AcquireAsync(Icon(info), _grade(info.Grade), _catalog, info.AssetKey);
        return AwaitAcquisitionAsync(version, animation);
    }

    private async UniTask AwaitAcquisitionAsync(int version, UniTask animation)
    {
        await animation;
        // 다른 슬롯의 구매가 먼저 시작돼도 이전 구매가 시너지로 넘어가지 않게 한다.
        if (version != _purchaseVersion)
        {
            throw new OperationCanceledException();
        }
    }

    public void PlayResult(EnhancePresentationPlan plan)
    {
        if (plan?.Result == null)
        {
            return;
        }
        var result = plan.Result;
        // 최종 도전·특수 연출은 공개가 끝난 뒤에야 Cooldown에 들어간다.
        // 슬롯의 숫자가 이전 값이면 연출 시작 전에 이미 반영한 장착 상태를 읽는다.
        if (plan.IsBlocking && NeedsChargeRefresh(result.RelicChanges))
        {
            RefreshAsync(result.NewCombo).Forget();
        }
        if (result.IsDestroyed && _slots != null)
        {
            // 계승해도 유물 인스턴스는 그대로라 슬롯 소유자 변경만으로는 이전 검의 방어 표시가 사라지지 않는다.
            foreach (var slot in Views)
            {
                if (slot.Effects != null)
                {
                    slot.Effects.ClearProtection();
                }
            }
        }
        PlayActions(result.RelicChanges, result.IsDestroyed ? null : result.Protection, result.AppliedDelta, true);
    }

    private bool NeedsChargeRefresh(RelicActionDto changes)
    {
        if (_state == null || changes?.Changed == null)
        {
            return false;
        }
        foreach (var change in changes.Changed)
        {
            if (change?.RelicId != "R18")
            {
                continue;
            }
            var item = Item(change.SlotIndex);
            if (item?.RelicId == change.RelicId && item.InstanceId == change.InstanceId)
            {
                return item.CurrentCharges != change.CurrentCharges;
            }
        }
        return false;
    }

    public void PlayActions(RelicActionDto changes, EnhanceProtectionDto protection = null, int appliedDelta = 0,
        bool resultOwnsProtectionSound = false)
    {
        if (!isActiveAndEnabled || changes == null)
        {
            return;
        }
        if (_definition == null || _grade == null)
        {
            return;
        }
        if (_slots == null)
        {
            return;
        }

        // 한 슬롯의 보호와 소멸은 순서대로, 서로 다른 슬롯은 동시에 재생한다.
        var actions = Views.Where(slot => slot != null && slot.Effects != null)
            .Select(slot =>
            {
                var item = _state == null ? null : Item(slot.Index);
                return (slot, item, Cue: RelicEffectCue.ForSlot(changes, protection, slot.Index, item));
            })
            .Where(action => action.Cue != null)
            .OrderBy(action => action.Cue.Priority);
        int voices = 0;
        foreach (var (slot, item, cue) in actions)
        {
            if (item != null && item.RelicId != cue.RelicId)
            {
                continue;
            }

            var info = _definition(cue.RelicId);
            if (info == null || !slot.Effects.isActiveAndEnabled)
            {
                continue;
            }
            var grade = _grade(info.Grade);
            if (grade == null)
            {
                continue;
            }
            bool audible = cue.CanPlaySound(resultOwnsProtectionSound, voices);
            if (audible)
            {
                voices++;
            }
            slot.Effects.PlayAsync(cue, Icon(info), grade, _catalog, info.AssetKey,
                _status, audible, appliedDelta).Forget();
        }
    }

    private UserRelicDto Item(int index)
    {
        return _state.Slots.FirstOrDefault(x => x.SlotIndex == index);
    }

    private string Describe(int index)
    {
        var item = Item(index);
        if (item == null)
        {
            return EmptySlot;
        }

        var info = _definition(item.RelicId);
        return $"{info.Name}   ·   {_grade(info.Grade).Name}   ·   보유\n{info.EffectText}\n{Status(item)}";
    }

    private string Status(UserRelicDto item)
    {
        string active = _synergy?.Invoke(item.RelicId);
        return RelicText.Current(item) + (string.IsNullOrEmpty(active) ? "" : $"\n★ 활성 시너지   {active}");
    }

    // 관리창은 이름을 크게 따로 쓰고, 효과를 강조색으로 표시한다.
    private void ShowSelection()
    {
        var item = Item(_selected);
        var info = item == null ? null : _definition(item.RelicId);
        _detail.text = item == null
            ? EmptySlot
            : $"<color=#94E4B0>{info.EffectText}</color>\n{_grade(info.Grade).Name}   ·   {Status(item)}";
        string title = item == null ? "빈 슬롯" : info.Name;
        _detailName.text = _moving ? "옮길 칸을 선택하세요" : title;
        _moveButton.interactable = item != null;
        _moveLabel.text = _moving ? "이동 취소" : "위치 변경";
        _selection.position = PanelViews[_selected].transform.position;
        SelectionChanged?.Invoke();
    }

    // 버튼으로도 드래그와 같은 이동 요청을 보낸다. 선택한 유물을 두고 옮길 칸을 누른다.
    private void ToggleMove()
    {
        if (_moving)
        {
            CancelMove();
            return;
        }
        if (!CanInteract || _pointer != null)
        {
            return;
        }
        if (!IsOpen || Item(_selected) == null)
        {
            return;
        }

        _pages.ShowDetail();
        _from = _selected;
        _moving = true;
        ShowSelection();
    }

    private void CancelMove()
    {
        if (!_moving)
        {
            return;
        }
        HideTooltip();
        _moving = false;
        if (_state != null)
        {
            ShowSelection();
        }
    }

    private void Toggle()
    {
        if (!CanToggleManagement)
        {
            return;
        }

        if (TryDismissManagement())
        {
            return;
        }

        ShowManagement(_selected);
    }

    public void Open(int index)
    {
        if (!CanInteract || !CanOpenManagement)
        {
            return;
        }

        if (_moving)
        {
            CancelMove();
            if (_from != index)
            {
                MoveAsync(_from, index).Forget();
            }
            return;
        }

        ShowManagement(index);
    }

    internal void ShowRelated(string[] required, string tooltip)
    {
        if (required == null || required.Length == 0)
        {
            return;
        }
        if (!CanInteract || !CanOpenManagement)
        {
            return;
        }
        // 배지 표시 뒤 교체된 유물의 예전 슬롯으로 이동하지 않는다.
        var slots = _state.Slots;
        if (!required.All(id => slots.Any(slot => slot.RelicId == id)))
        {
            return;
        }
        if (!string.IsNullOrEmpty(tooltip))
        {
            ShowTooltip(tooltip);
            return;
        }
        Open(slots.First(slot => slot.RelicId == required[0]).SlotIndex);
    }

    private void ShowManagement(int index)
    {
        HideTooltip();
        _selected = index;
        ShowSelection();
        if (!IsOpen)
        {
            _pages.ShowDetail();
            _popup.SetActive(true);
            FitManagement();
            PopupChanged?.Invoke(true);
        }
    }

    public bool TryDismissManagement()
    {
        if (_popup == null || !IsOpen)
        {
            return false;
        }

        CancelDrag(_pointer);
        CancelMove();
        _popup.SetActive(false);
        PlaceTutorialTarget((RectTransform)_slots.parent);
        PopupChanged?.Invoke(false);
        return true;
    }

    public void Hover(int index)
    {
        if (!CanInteract)
        {
            return;
        }

        if (Previewing)
        {
            if (_from != index)
            {
                PreviewAsync(index).Forget();
            }

            return;
        }

        _hoverAvailable = CanOpenManagement;
        string action = _hoverAvailable.Value ? "[R] 유물 관리" : "상점·보관함을 닫은 뒤 관리할 수 있습니다.";
        ShowTooltip($"{Describe(index)}\n{action}");
    }

    private async UniTask PreviewAsync(int index)
    {
        int version = ++_previewVersion;
        var result = await _preview(_from, index, _combo);
        if (this == null || version != _previewVersion)
        {
            return;
        }

        if (!CanInteract || !Previewing)
        {
            return;
        }

        foreach (var slot in Views.Concat(PanelViews))
        {
            slot.ShowLinks(_state, result.After);
        }

        ShowTooltip(RelicText.Preview(result, id => _definition(id).Name));
    }

    private void ShowTooltip(string text)
    {
        if (IsOpen && !Previewing)
        {
            return;
        }
        var hint = (RectTransform)_tooltip.transform.parent;
        var body = _tooltip.rectTransform;
        _hintOrigin ??= (hint.anchoredPosition, hint.sizeDelta, body.sizeDelta);
        var origin = _hintOrigin.Value;
        if (IsOpen)
        {
            PlacePreview(hint, origin.Size - origin.Text);
            _tooltip.text = text;
            hint.gameObject.SetActive(true);
            return;
        }

        hint.anchoredPosition = origin.Position;
        hint.sizeDelta = origin.Size;
        body.sizeDelta = origin.Text;
        var bounds = (RectTransform)transform;
        if (bounds.rect.width > 0 && bounds.rect.height > 0)
        {
            float center = bounds.InverseTransformPoint(hint.position).y;
            float space = Mathf.Min(bounds.rect.yMax - center, center - bounds.rect.yMin);
            if (space <= 0)
            {
                hint.gameObject.SetActive(false);
                return;
            }
            float fit = Mathf.Min(bounds.rect.width / hint.rect.width, 2f * space / hint.rect.height);
            hint.localScale = Vector3.one * Mathf.Min(1f, fit);
        }
        _tooltip.text = text;
        hint.gameObject.SetActive(true);
    }

    // 관리 중에는 슬롯·종합 능력치·버튼을 가리지 않게 선택 유물의 설명 영역에만 예상 효과를 겹친다.
    private void PlacePreview(RectTransform hint, Vector2 padding)
    {
        hint.position = _previewArea.TransformPoint(_previewArea.rect.center);
        hint.localScale = Vector3.one * (_previewArea.lossyScale.x / hint.parent.lossyScale.x);
        hint.sizeDelta = _previewArea.rect.size;
        _tooltip.rectTransform.sizeDelta = _previewArea.rect.size - padding;
    }

    public void HideTooltip()
    {
        _previewVersion++;
        if (Previewing && _slots != null)
        {
            foreach (var slot in Views.Concat(PanelViews))
            {
                slot.ShowLinks(_state, null);
            }
        }

        if (_tooltip != null && _tooltip.transform.parent != null)
        {
            _tooltip.transform.parent.gameObject.SetActive(false);
        }
    }

    public void Begin(int index, PointerEventData data)
    {
        ApplyLayoutChange();
        if (!CanInteract || _pointer != null)
        {
            return;
        }

        var item = Item(index);
        if (item == null)
        {
            return;
        }

        CancelMove();
        HideTooltip();
        // 시너지 목록을 보던 중이면 예상 효과와 현재 능력치를 비교할 수 있는 화면으로 돌아온다.
        _pages.ShowDetail();
        _pointer = data;
        _from = index;
        if (_ghostIcon != null)
        {
            _ghostIcon.sprite = Icon(_definition(item.RelicId));
            _ghostIcon.enabled = _ghostIcon.sprite != null;
            _ghostIcon.preserveAspect = true;
            _ghostIcon.raycastTarget = false;
        }

        _ghost.text = RelicText.IconFallback(item, _ghostIcon != null && _ghostIcon.enabled);
        _ghost.gameObject.SetActive(true);
        Drag(data);
    }

    public void Drag(PointerEventData data)
    {
        if (data != _pointer || !CanInteract)
        {
            return;
        }

        var parent = (RectTransform)_ghost.transform.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, data.position, data.pressEventCamera, out var point);
        _ghost.rectTransform.anchoredPosition = point;
    }

    public void CancelDrag(PointerEventData data)
    {
        if (data != _pointer)
        {
            return;
        }

        HideTooltip();
        _pointer = null;
        if (_ghost != null)
        {
            _ghost.gameObject.SetActive(false);
        }
    }

    public void Drop(int index, PointerEventData data)
    {
        ApplyLayoutChange();
        if (_pointer == null || data != _pointer)
        {
            return;
        }

        CancelDrag(data);
        if (CanInteract && _from != index)
        {
            MoveAsync(_from, index).Forget();
        }
    }

    private async UniTask MoveAsync(int from, int to)
    {
        int version = ++_layoutVersion;
        _pending = true;
        try
        {
            // 응답이 확정될 때까지 원래 배치를 유지한다.
            var result = await _move(from, to);
            if (this == null || version != _layoutVersion)
            {
                return;
            }

            // GameRequestManager는 이미 지난 응답을 null로 돌려준다.
            if (result == null)
            {
                return;
            }
            if (!result.Success)
            {
                _summary.text = "이동하지 못했습니다.\n" + RelicText.Stats(_state);
                return;
            }

            await ReadLayoutAsync(version, to);
        }
        catch (OperationCanceledException)
        {
            // 취소된 요청은 현재 화면에 거절 문구를 남기지 않는다.
        }
        catch (Exception exception)
        {
            if (this != null && version == _layoutVersion)
            {
                Debug.LogException(exception);
                _summary.text = "이동하지 못했습니다.\n" + RelicText.Stats(_state);
            }
        }
        finally
        {
            EndRequest(version);
        }
    }
}
