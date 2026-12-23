using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 구매 버튼은 비활성 상태로 유지하고 재화 부족 안내만 받는다.
public class ShopShortageView : MonoBehaviour, IPointerClickHandler
{
    private Button _button;
    private Action _notify;

    public static void Bind(Button button, Action notify)
    {
        var view = button.gameObject.AddComponent<ShopShortageView>();
        view._button = button;
        view._notify = notify;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !_button.interactable)
        {
            _notify();
        }
    }
}
