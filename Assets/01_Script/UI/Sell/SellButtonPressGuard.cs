using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 버튼을 놓을 때 호출되는 판매가 잠금 중의 누름이나 이전 장비의 클릭을 이어받지 않게 한다.
public class SellButtonPressGuard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private Func<Guid?> _target;
    private (int Pointer, Guid Equipment)? _press;

    public void Initialize(Func<Guid?> target)
    {
        _target = target;
        Cancel();
    }

    public void Cancel() => _press = null;

    private void OnDisable() => Cancel();

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        Cancel();
        if (_target?.Invoke() is not Guid id)
        {
            data.eligibleForClick = false;
            return;
        }
        _press = (data.pointerId, id);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        if (_press is not { } press || press.Pointer != data.pointerId)
        {
            data.eligibleForClick = false;
            return;
        }
        Cancel();
        if (_target?.Invoke() != press.Equipment)
        {
            data.eligibleForClick = false;
        }
    }
}
