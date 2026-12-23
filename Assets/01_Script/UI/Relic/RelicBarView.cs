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

    private RequestStatusManager _status;
    private MoveRelicUseCase _move;
    private GetRelicMovePreviewUseCase _preview;
    private GetRelicSummaryUseCase _summaryUseCase;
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
    private int _previewVersion;
    private RelicSlotView[] _views;

    private RelicSlotView[] Views => _views ??= _slots.GetComponentsInChildren<RelicSlotView>(true);

    public event Action<bool> PopupChanged;

    public bool IsOpen => _popup.activeSelf;
    private bool Locked => _status == null || _status.IsInputLocked;
    private bool Blocked => Locked || _pending;
    private bool CanInteract => isActiveAndEnabled && HasState;
    private bool HasState => !Blocked && _state != null;

    public void Initialize(RequestStatusManager status, MoveRelicUseCase move, GetRelicMovePreviewUseCase preview,
        GetRelicSummaryUseCase summary, InputAction open, Func<string, RelicDto> definition,
        Func<string, RelicGradeDto> grade, Func<string, string> synergy)
    {
        _status = status;
        _move = move;
        _preview = preview;
        _summaryUseCase = summary;
        _open = open;
        _definition = definition;
        _grade = grade;
        _synergy = synergy;
    }

    private void Awake()
    {
        _manage.onClick.AddListener(Toggle);
        _close.onClick.AddListener(Toggle);
    }

    private void Update()
    {
        if (!CanInteract)
        {
            CancelDrag(_pointer);
            return;
        }

        if (_open?.WasPressedThisFrame() == true)
        {
            Toggle();
        }
    }

    private void OnDisable()
    {
        CancelDrag(_pointer);
        Close();
    }

    public async UniTask RefreshAsync(int combo)
    {
        _combo = combo;
        var state = await _summaryUseCase.ExecuteAsync(combo);
        if (this == null)
        {
            return;
        }

        Show(state);
    }

    public void Show(RelicStatSummary state)
    {
        CancelDrag(_pointer);
        _state = state;
        foreach (var slot in Views)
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

        _detail.text = Describe(_selected);
        _summary.text = RelicText.Stats(state);
    }

    private Sprite Icon(RelicDto info)
    {
        if (_catalog == null)
        {
            return null;
        }

        return _catalog.GetIcon(info.AssetKey) ?? _catalog.GetIcon(info.RelicId);
    }

    public UniTask AcquireAsync(ShopResponseDto result)
    {
        var effect = Views.FirstOrDefault(slot => slot.Index == result.RelicSlot)?.Effects;
        if (effect == null || !isActiveAndEnabled)
        {
            return UniTask.CompletedTask;
        }

        var info = _definition(result.RelicId);
        return effect.AcquireAsync(Icon(info), _grade(info.Grade), _catalog, info.AssetKey);
    }

    public void PlayResult(EnhancePresentationPlan plan)
    {
        PlayActions(plan.Result.RelicChanges, plan.Result.Protection);
    }

    public void PlayActions(RelicActionDto changes, EnhanceProtectionDto protection = null)
    {
        if (!gameObject.activeInHierarchy || changes == null)
        {
            return;
        }

        // 한 슬롯의 보호와 소멸은 순서대로, 서로 다른 슬롯은 동시에 재생한다.
        foreach (var slot in Views)
        {
            var cue = RelicEffectCue.ForSlot(changes, protection, slot.Index);
            if (cue == null || slot.Effects == null)
            {
                continue;
            }

            var info = _definition(cue.RelicId);
            slot.Effects.PlayAsync(cue, Icon(info), _grade(info.Grade), _catalog, info.AssetKey).Forget();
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
            return "빈 슬롯입니다. 유물을 이곳으로 끌어 놓으세요.";
        }

        var info = _definition(item.RelicId);
        string counter = RelicText.Counter(item);
        string usage = item.MaxUses.HasValue ? "남은 횟수" : "충전";
        string count = counter.Length > 0 ? $"   {usage} {counter}" : "";
        return $"{info.Name}   ·   {_grade(info.Grade).Name}\n{info.EffectText}\n" +
            $"효과 ×{item.Multiplier:0.##}{count}\n{_synergy?.Invoke(item.RelicId)}";
    }

    private void Toggle()
    {
        if (!CanInteract || _pointer != null)
        {
            return;
        }

        if (IsOpen)
        {
            Close();
            return;
        }

        Open(_selected);
    }

    public void Open(int index)
    {
        if (!CanInteract || _pointer != null)
        {
            return;
        }

        HideTooltip();
        _selected = index;
        _detail.text = Describe(index);
        if (!IsOpen)
        {
            _popup.SetActive(true);
            PopupChanged?.Invoke(true);
        }
    }

    private void Close()
    {
        if (IsOpen)
        {
            _popup.SetActive(false);
            PopupChanged?.Invoke(false);
        }
    }

    public void Hover(int index)
    {
        if (!CanInteract)
        {
            return;
        }

        if (_pointer != null)
        {
            if (_from != index)
            {
                PreviewAsync(index).Forget();
            }

            return;
        }

        if (Item(index) != null)
        {
            ShowTooltip(Describe(index));
        }
    }

    private async UniTask PreviewAsync(int index)
    {
        int version = ++_previewVersion;
        var result = await _preview.ExecuteAsync(_from, index, _combo);
        if (this == null || version != _previewVersion)
        {
            return;
        }

        if (!CanInteract || _pointer == null)
        {
            return;
        }

        foreach (var slot in Views)
        {
            slot.ShowLinks(_state, result.After);
        }

        ShowTooltip(RelicText.Preview(result));
    }

    private void ShowTooltip(string text)
    {
        _tooltip.text = text;
        _tooltip.transform.parent.gameObject.SetActive(true);
    }

    public void HideTooltip()
    {
        _previewVersion++;
        if (_pointer != null)
        {
            foreach (var slot in Views)
            {
                slot.ShowLinks(_state, null);
            }
        }

        _tooltip.transform.parent.gameObject.SetActive(false);
    }

    public void Begin(int index, PointerEventData data)
    {
        if (!CanInteract || _pointer != null)
        {
            return;
        }

        var item = Item(index);
        if (item == null)
        {
            return;
        }

        HideTooltip();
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
        _ghost.gameObject.SetActive(false);
    }

    public void Drop(int index, PointerEventData data)
    {
        if (!CanInteract || data != _pointer)
        {
            return;
        }

        CancelDrag(data);
        if (_from != index)
        {
            MoveAsync(_from, index).Forget();
        }
    }

    private async UniTask MoveAsync(int from, int to)
    {
        _pending = true;
        try
        {
            // 응답이 확정될 때까지 원래 배치를 유지한다.
            var result = await _move.ExecuteAsync(from, to);
            if (this == null)
            {
                return;
            }

            if (result?.Success == true)
            {
                _selected = to;
                await RefreshAsync(_combo);
            }
            else
            {
                _summary.text = "이동하지 못했습니다.\n" + RelicText.Stats(_state);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (this != null)
            {
                _summary.text = "이동하지 못했습니다.\n" + RelicText.Stats(_state);
            }
        }
        finally
        {
            _pending = false;
        }
    }
}
