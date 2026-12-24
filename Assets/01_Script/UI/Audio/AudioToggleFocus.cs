using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 선택한 소리 스위치에 테두리를 둘러 켜짐 표시와 별개로 색과 형태를 구분한다.
public sealed class AudioToggleFocus : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerExitHandler
{
    // 타이틀 로고와 같은 색이다. 버튼 테두리의 금색은 타이틀 배경의 금색 문양에 묻힌다.
    private static readonly Color BorderColor = new Color32(255, 241, 221, 255);
    private static readonly Vector2[] Sides = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
    private const float Thickness = 3;

    // 스위치 그림의 바깥 2픽셀은 투명하다. 띠가 그림의 어두운 가장자리에 바로 닿게 한다.
    private const float Outset = 1;
    private readonly Image[] _border = new Image[Sides.Length];
    private bool _byPointer;

    // Outline은 그림의 색에 테두리 색을 곱해 어두운 가장자리에서는 보이지 않는다. 단색 띠를 네 변에 따로 놓는다.
    public void Connect(Graphic target)
    {
        for (int i = 0; i < Sides.Length; i++)
        {
            _border[i] = CreateSide(target, Sides[i]);
        }
    }

    private static Image CreateSide(Graphic target, Vector2 side)
    {
        var item = new GameObject("Focus", typeof(RectTransform), typeof(Image));
        item.layer = target.gameObject.layer;
        var rect = (RectTransform)item.transform;
        rect.SetParent(target.transform, false);
        rect.anchorMin = Vector2.Max(side, Vector2.zero);
        rect.anchorMax = Vector2.one + Vector2.Min(side, Vector2.zero);
        rect.anchoredPosition = side * (Outset - (Thickness / 2));
        // 변을 따라서는 모서리까지 늘이고, 변의 수직 방향은 두께만 남긴다.
        rect.sizeDelta = side.x == 0 ? new Vector2(Outset * 2, Thickness) : new Vector2(Thickness, Outset * 2);

        var image = item.GetComponent<Image>();
        image.color = BorderColor;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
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
        foreach (var side in _border)
        {
            if (side != null)
            {
                side.enabled = selected;
            }
        }
    }
}
