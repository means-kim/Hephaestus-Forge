using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 비활성 버튼도 포인터로 사유를 볼 수 있다. 클릭 여부는 버튼과 기존 부족 안내가 결정한다.
public class ShopActionHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    private Button _button;
    private Action<string> _show;
    private Func<string> _text;
    private bool _pressedEnabled;

    public static void Bind(Button button, Action<string> show, Func<string> text)
    {
        var hint = button.gameObject.AddComponent<ShopActionHint>();
        hint._button = button;
        hint._show = show;
        hint._text = text;
    }

    public void OnPointerEnter(PointerEventData data) => _show(_text());

    public void OnPointerExit(PointerEventData data)
    {
        _show(null);
        ClearSelection(transform);
    }

    public void OnPointerDown(PointerEventData data) => _pressedEnabled = _button.IsInteractable();

    public void OnPointerUp(PointerEventData data)
    {
        // 처리 중 눌렀다가 완료 후 놓은 입력으로 다음 거래를 시작하지 않는다.
        if (!_pressedEnabled && _button.IsInteractable())
        {
            data.eligibleForClick = false;
        }
        _pressedEnabled = false;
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
