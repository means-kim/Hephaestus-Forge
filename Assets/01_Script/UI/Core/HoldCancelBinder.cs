using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 최종 강화 버튼을 누르고 있는지 기억하고, ESC와 일시정지가 홀드를 먼저 취소하게 한다. 홀드 버튼과 같은 오브젝트에 붙인다.
public class HoldCancelBinder : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private HoldButtonView _holdButton;
    private Action _cancel;
    private bool _isHeld;

    public void Initialize(HoldButtonView holdButton, Action cancel)
    {
        _holdButton = holdButton;
        _cancel = cancel;
        _holdButton.Completed += Release;
    }

    // 취소한 홀드가 있으면 true다.
    public bool Cancel()
    {
        if (!_isHeld)
        {
            return false;
        }

        Release();
        _cancel();
        return true;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            _isHeld = true;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData == null || eventData.button == PointerEventData.InputButton.Left)
        {
            Release();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Release();
    }

    private void OnDisable()
    {
        Release();
    }

    private void OnDestroy()
    {
        if (_holdButton != null)
        {
            _holdButton.Completed -= Release;
        }
    }

    private void Release()
    {
        _isHeld = false;
    }
}
