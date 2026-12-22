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

    public int Index => transform.GetSiblingIndex();

    public void Show(UserRelicDto item, Color color, bool synergy)
    {
        _frame.color = color;
        _label.text = item?.RelicId ?? "—";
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

    public void OnPointerEnter(PointerEventData data)
    {
        _bar.Hover(Index);
    }

    public void OnPointerExit(PointerEventData data)
    {
        _bar.HideTooltip();
    }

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
