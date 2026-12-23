using System;
using UnityEngine;

// 첫 강화 안내의 전체 화면 버튼에서 일시정지 버튼 자리만 비워, 그 클릭이 강화로 바뀌지 않게 한다.
public class TutorialStrikeArea : MonoBehaviour, ICanvasRaycastFilter
{
    private Func<RectTransform> _excluded;

    public void Initialize(Func<RectTransform> excluded)
    {
        _excluded = excluded;
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        RectTransform area = _excluded?.Invoke();
        if (area == null || !area.gameObject.activeInHierarchy)
        {
            return true;
        }
        return !RectTransformUtility.RectangleContainsScreenPoint(area, screenPoint, eventCamera);
    }
}
