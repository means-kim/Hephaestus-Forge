using UnityEngine;

// 대장간 화면이 흔들리거나 확대될 때, 캔버스 밖에 있는 장비도 같은 만큼 움직여 모루에서 떨어져 보이지 않게 한다.
public class GameFeelFollowView : MonoBehaviour
{
    // 화면 전체를 덮는 부모의 가운데가 원래 자리다.
    [SerializeField] private RectTransform _frame;

    private Vector3 _position;
    private Vector3 _scale;

    private void Awake()
    {
        _position = transform.position;
        _scale = transform.localScale;
    }

    private void LateUpdate()
    {
        // 파괴 연출은 크기를 0으로 만들어 새 장비를 숨긴다. 여기서 되살리면 검이 두 자루로 보인다.
        if (transform.localScale == Vector3.zero)
        {
            return;
        }
        Vector3 center = _frame.parent.position;
        Vector3 moved = _frame.position + (_position - center) * _frame.localScale.x;
        transform.position = new Vector3(moved.x, moved.y, _position.z);
        transform.localScale = _scale * _frame.localScale.x;
    }

    private void OnDisable()
    {
        transform.position = _position;
        transform.localScale = _scale;
    }
}
