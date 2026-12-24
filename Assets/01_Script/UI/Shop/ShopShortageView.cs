using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 구매 버튼은 비활성 상태로 유지하고 재화 부족 안내만 받는다.
public class ShopShortageView : MonoBehaviour, IPointerUpHandler
{
    private Button _button;
    private Action _notify;
    private int? _pointer;

    internal void Begin(int pointer) => _pointer = pointer;

    internal void CancelPress() => _pointer = null;

    private void OnDisable() => CancelPress();

    public static void Bind(Button button, Action notify)
    {
        var view = button.gameObject.AddComponent<ShopShortageView>();
        view._button = button;
        view._notify = notify;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_pointer != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        _pointer = null;
        if (_button.interactable || eventData.dragging)
        {
            return;
        }
        var target = eventData.pointerCurrentRaycast.gameObject;
        if (target != null && target.transform.IsChildOf(transform))
        {
            _notify();
        }
    }
}
