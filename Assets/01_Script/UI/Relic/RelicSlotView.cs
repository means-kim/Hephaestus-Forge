using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RelicSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [SerializeField] private RelicBarView _bar;
    [SerializeField] private Image _frame;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private TMP_Text _counter;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _rightLink;
    [SerializeField] private Image _previewLink;
    [SerializeField] private Image _previewHighlight;
    [SerializeField] private RelicEffectView _effects;

    public int Index => transform.GetSiblingIndex();
    public RelicEffectView Effects => _effects;
    public bool IsHovered { get; private set; }

    public void Show(UserRelicDto item, Color color, bool synergy, Sprite icon = null)
    {
        // 관리창의 큰 칸에는 연출 레이어가 없다.
        if (_effects != null)
        {
            _effects.RefreshOwner(item, _counter.rectTransform);
        }
        _frame.color = color;
        if (_icon != null)
        {
            _icon.sprite = item == null ? null : icon;
            _icon.enabled = _icon.sprite != null;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
        }

        _label.text = RelicText.IconFallback(item, _icon != null && _icon.enabled);
        _counter.text = RelicText.Counter(item);
        if (item?.Multiplier > 1m)
        {
            _counter.text += " ↑";
        }

        if (synergy)
        {
            _counter.text += " ★";
        }
    }

    public void ShowLinks(RelicStatSummary current, RelicStatSummary preview)
    {
        bool active = RelicConnections.HasLine(current, Index);
        bool expected = RelicConnections.HasLine(preview, Index);
        SetLine(_rightLink, active);
        SetLine(_previewLink, expected);
        SetLine(_previewHighlight, RelicConnections.IsAffected(current, preview, Index));
    }

    private static void SetLine(Image image, bool visible)
    {
        if (image != null)
        {
            image.raycastTarget = false;
            image.enabled = visible;
        }
    }

    public void OnPointerEnter(PointerEventData data)
    {
        IsHovered = true;
        _bar.Hover(Index);
    }

    public void OnPointerExit(PointerEventData data)
    {
        IsHovered = false;
        _bar.HideTooltip();
    }

    private void OnDisable() => IsHovered = false;

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && !data.dragging)
        {
            _bar.Open(Index);
        }
    }

    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left)
        {
            data.eligibleForClick = false;
            _bar.Begin(Index, data);
        }
    }

    public void OnDrag(PointerEventData data)
    {
        _bar.Drag(data);
    }

    public void OnDrop(PointerEventData data)
    {
        _bar.Drop(Index, data);
    }

    public void OnEndDrag(PointerEventData data)
    {
        _bar.CancelDrag(data);
    }
}
