using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 연출 중 뒤쪽 버튼의 누름을 대신 받는다. 버튼이 없는 곳은 그대로 통과시켜 기존 스킵과 입력 기록을 유지한다.
public class BuffInputShield : MonoBehaviour, ICanvasRaycastFilter, IPointerDownHandler
{
    private Action _pressed;

    // 스킵 버튼 바로 뒤에 놓아 스킵 버튼만 이 화면보다 먼저 누를 수 있다.
    public static BuffInputShield Create(Transform root, Transform skip, Action pressed)
    {
        var node = new GameObject("InputShield", typeof(RectTransform), typeof(Image));
        node.layer = root.gameObject.layer;
        node.GetComponent<Image>().color = Color.clear;
        var rect = (RectTransform)node.transform;
        rect.SetParent(root, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        if (skip.parent == root)
        {
            rect.SetSiblingIndex(skip.GetSiblingIndex());
        }
        var shield = node.AddComponent<BuffInputShield>();
        shield._pressed = pressed;
        node.SetActive(false);
        return shield;
    }

    public bool IsRaycastLocationValid(Vector2 point, Camera camera)
    {
        foreach (Selectable item in Selectable.allSelectablesArray)
        {
            if (item.transform is not RectTransform rect || rect.IsChildOf(transform.parent))
            {
                continue;
            }
            if (RectTransformUtility.RectangleContainsScreenPoint(rect, point, camera))
            {
                return true;
            }
        }
        return false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            _pressed?.Invoke();
        }
    }
}
