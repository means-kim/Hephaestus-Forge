using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 소리 스위치의 방향키 이동을 같은 메뉴 안으로 한정한다.
// 자동 이동은 창 뒤에 켜져 있는 대장간 버튼까지 고를 수 있어 쓰지 않는다.
public sealed class AudioToggleNavigation : MonoBehaviour, ISelectHandler
{
    private Selectable _self;
    private Selectable _left;
    private Selectable _right;
    private Transform _menu;

    public void Connect(Selectable left, Selectable right, Transform menu)
    {
        _self = GetComponent<Selectable>();
        _left = left;
        _right = right;
        _menu = menu;
        Link();
    }

    // 메뉴 버튼은 저장 유무에 따라 바뀌므로 선택될 때마다 위아래를 다시 찾는다.
    public void OnSelect(BaseEventData data) => Link();

    private void Link()
    {
        if (_self == null)
        {
            return;
        }
        _self.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = _left,
            selectOnRight = _right,
            selectOnUp = Find(Vector3.up),
            selectOnDown = Find(Vector3.down)
        };
    }

    private Selectable Find(Vector3 direction)
    {
        if (_menu == null)
        {
            return null;
        }
        Selectable best = null;
        float nearestRow = float.PositiveInfinity;
        float nearestColumn = float.PositiveInfinity;
        foreach (var item in _menu.GetComponentsInChildren<Selectable>())
        {
            // 같은 줄의 스위치는 좌우로만 오간다.
            if (item.transform.parent == transform.parent || !CanSelect(item))
            {
                continue;
            }
            var offset = item.transform.position - transform.position;
            float forward = Vector3.Dot(direction, offset);
            if (forward <= 0)
            {
                continue;
            }
            // 넓은 화면에서 첫 줄을 건너뛰지 않도록 같은 줄에서만 가로 거리를 비교한다.
            float horizontal = Mathf.Abs(offset.x);
            if (forward < nearestRow || (forward == nearestRow && horizontal < nearestColumn))
            {
                nearestRow = forward;
                nearestColumn = horizontal;
                best = item;
            }
        }
        return best;
    }

    private static bool CanSelect(Selectable item) =>
        item.IsInteractable() && item.navigation.mode != Navigation.Mode.None;
}
