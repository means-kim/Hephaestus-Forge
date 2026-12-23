using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 창으로 돌아오려고 누른 클릭을 놓을 때 축복까지 건너뛰지 않게 한다.
public class BuffSkipPressGuard : MonoBehaviour, IPointerDownHandler
{
    private Func<bool> _accepts;

    public void Initialize(Func<bool> accepts) => _accepts = accepts;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_accepts?.Invoke() == false)
        {
            eventData.eligibleForClick = false;
        }
    }
}
