using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 선택한 소리 스위치에 테두리를 둘러 켜짐 표시와 별개로 색과 형태를 구분한다.
public sealed class AudioToggleFocus : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerExitHandler
{
    // 타이틀 버튼의 테두리와 같은 색과 두께다.
    private static readonly Color BorderColor = new(0.9137255f, 0.6745098f, 0.38039216f, 1);
    private static readonly Vector2 BorderSize = new(3, -3);
    private Outline _border;
    private bool _byPointer;

    public void Connect(Graphic target)
    {
        _border = target.gameObject.AddComponent<Outline>();
        _border.effectColor = BorderColor;
        _border.effectDistance = BorderSize;
        _border.enabled = false;
    }

    public void OnSelect(BaseEventData data)
    {
        _byPointer = data is PointerEventData;
        Show(true);
    }

    public void OnDeselect(BaseEventData data) => Show(false);

    // 마우스로 고른 강조만 포인터와 함께 끝낸다. 방향키로 고른 위치는 남긴다.
    public void OnPointerExit(PointerEventData data)
    {
        if (!_byPointer)
        {
            return;
        }
        Show(false);
        var events = EventSystem.current;
        // 강조 없이 선택만 남으면 Enter가 보이지 않는 스위치를 바꾼다.
        if (events != null && events.currentSelectedGameObject == gameObject)
        {
            events.SetSelectedGameObject(null);
        }
    }

    // 창을 닫아도 선택이 남을 수 있으므로 다시 열 때 실제 선택에 맞춘다.
    private void OnEnable()
    {
        var events = EventSystem.current;
        Show(events != null && events.currentSelectedGameObject == gameObject);
    }

    private void OnDisable() => Show(false);

    private void Show(bool selected)
    {
        if (_border != null)
        {
            _border.enabled = selected;
        }
    }
}
