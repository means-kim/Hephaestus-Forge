using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 버튼이 잠겼을 때 누른 입력을 잠금이 풀린 뒤에 놓아도 클릭으로 처리하지 않는다.
// 클릭 여부는 놓기 이벤트보다 먼저 정해지므로 놓을 때가 아니라 누를 때 막는다.
public class TargetPressGuard : MonoBehaviour, IPointerDownHandler
{
    private PointerEventData _press;

    public void OnPointerDown(PointerEventData eventData)
    {
        _press = eventData;
        if (!GetComponent<Button>().IsInteractable())
        {
            Drop();
        }
    }

    // 회차에 다시 들어오면 그 전에 누르고 있던 입력을 버린다.
    public void Drop()
    {
        if (_press != null)
        {
            _press.eligibleForClick = false;
        }
        _press = null;
    }
}
