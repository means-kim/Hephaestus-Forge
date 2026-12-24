using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 화면 전환 때만 선택을 예약한다. 이후의 포인터 선택과 방향키 이동은 EventSystem에 맡긴다.
internal sealed class MenuSelection
{
    private Selectable _pending;

    public void Change(Transform owner, Selectable target)
    {
        if (target != null && !target.isActiveAndEnabled)
        {
            target = null;
        }
        _pending = target;
        var system = EventSystem.current;
        if (system == null || system.alreadySelecting)
        {
            return;
        }
        var selected = system.currentSelectedGameObject;
        if (selected == null)
        {
            return;
        }
        // 닫히는 화면은 새 화면의 선택을 지우지 않는다.
        if (target != null || selected.transform.IsChildOf(owner))
        {
            system.SetSelectedGameObject(null);
        }
    }

    // Submit을 처리한 뒤 실행한다. 진입 키를 누른 채로는 다음 버튼을 선택하지 않는다.
    public void Apply()
    {
        var system = EventSystem.current;
        if (_pending == null || system == null)
        {
            return;
        }
        if (system.currentSelectedGameObject != null || !_pending.isActiveAndEnabled)
        {
            _pending = null;
            return;
        }
        if (!Application.isFocused || system.alreadySelecting)
        {
            return;
        }
        if (system.currentInputModule is InputSystemUIInputModule module)
        {
            var submit = module.submit?.action;
            if (submit != null && submit.IsPressed())
            {
                return;
            }
        }
        var target = _pending;
        _pending = null;
        if (target.IsInteractable())
        {
            target.Select();
        }
    }
}
