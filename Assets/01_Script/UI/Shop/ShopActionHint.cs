using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 비활성 버튼도 사유를 표시하되 거래 클릭은 누를 때 차단한다.
public class ShopActionHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler
{
    private Button _button;
    private Action<string> _show;
    private Func<string> _text;
    private Func<bool> _canPress;

    public static void Bind(Button button, Action<string> show, Func<string> text, Func<bool> canPress = null)
    {
        var hint = Guard(button, canPress);
        hint._show = show;
        hint._text = text;
    }

    internal static ShopActionHint Guard(Button button, Func<bool> canPress)
    {
        var hint = button.gameObject.AddComponent<ShopActionHint>();
        hint._button = button;
        hint._canPress = canPress;
        return hint;
    }

    public void OnPointerEnter(PointerEventData data) => _show?.Invoke(_text());

    public void OnPointerExit(PointerEventData data)
    {
        if (_show != null)
        {
            _show(null);
            ClearSelection(transform);
        }
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        bool available = _canPress?.Invoke() ?? true;
        if (available && _button.IsInteractable())
        {
            return;
        }
        // 입력 모듈은 PointerUp 호출 전에 클릭 여부를 확정한다.
        data.eligibleForClick = false;
        if (available && !_button.interactable)
        {
            GetComponent<ShopShortageView>()?.Begin(data.pointerId);
        }
    }

    public static void ClearSelection(Transform panel)
    {
        var events = EventSystem.current;
        var selected = events != null ? events.currentSelectedGameObject : null;
        if (selected != null && selected.transform.IsChildOf(panel))
        {
            events.SetSelectedGameObject(null);
        }
    }
}
