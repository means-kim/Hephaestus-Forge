using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 잠금 중에 누르거나 누른 채 창이 닫힌 입력을, 놓을 때 교체로 처리하지 않는다.
// 클릭 여부는 놓기 이벤트보다 먼저 정해지므로 누를 때와 창이 닫힐 때 막는다.
public class StoragePressGuard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private Button _button;
    private Func<bool> _canPress;
    private PointerEventData _press;

    internal static void Bind(Button button, Func<bool> canPress = null)
    {
        var guard = button.gameObject.AddComponent<StoragePressGuard>();
        guard._button = button;
        guard._canPress = canPress;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        _press = data;
        if (_canPress?.Invoke() == false || !_button.IsInteractable())
        {
            Drop();
        }
    }

    // 입력 모듈은 같은 데이터를 다음 누름에도 쓴다. 놓은 뒤에도 갖고 있으면 창이 닫힐 때 다른 버튼의 클릭을 취소한다.
    public void OnPointerUp(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left)
        {
            _press = null;
        }
    }

    // 같은 버튼이 다른 장비의 확인창으로 다시 열려도 이전 누름이 이어지지 않는다.
    private void OnDisable() => Drop();

    private void Drop()
    {
        if (_press != null)
        {
            _press.eligibleForClick = false;
        }
        _press = null;
    }
}
