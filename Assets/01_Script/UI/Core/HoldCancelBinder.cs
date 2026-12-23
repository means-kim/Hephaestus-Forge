using System;
using UnityEngine;

// 버튼이 직접 관리하는 포인터·키보드 입력과 선택을 메뉴 진입 시 함께 해제한다.
public class HoldCancelBinder : MonoBehaviour
{
    private HoldButtonView _holdButton;
    private Action _cancel;

    public void Initialize(HoldButtonView holdButton, Action cancel)
    {
        _holdButton = holdButton;
        _cancel = cancel;
    }

    public bool Cancel()
    {
        if (_holdButton == null || !_holdButton.HasPendingInput)
        {
            return false;
        }

        _holdButton.CancelHold();
        _cancel();
        return true;
    }
}
