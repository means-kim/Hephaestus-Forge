using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

// 활성 장비, 슬롯, 모루에 붙인다. 판매 버튼 등 다른 도착지는 복귀시킨다.
public class StorageDragController : MonoBehaviour, IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private StorageSlotBarView _bar;
    [SerializeField] private DragPoint _point;
    [SerializeField] private int _slot;
    [SerializeField] private CanvasGroup _image;

    private Vector3 _origin;
    private bool _dragging;

    public void OnInitializePotentialDrag(PointerEventData data)
    {
        data.useDragThreshold = false;
    }

    public void OnDrag(PointerEventData data)
    {
        if (_point == DragPoint.Anvil || !_bar.Ready)
        {
            return;
        }

        if (!_dragging)
        {
            if (Vector2.Distance(data.position, data.pressPosition) < _bar.Config.DragThresholdPx)
            {
                return;
            }

            if (!_bar.BeginDrag(_point, _slot))
            {
                return;
            }

            data.eligibleForClick = false;
            _origin = _image.transform.position;
            _dragging = true;
            _image.blocksRaycasts = false;
            _image.alpha = 0.7f;
        }

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
            (RectTransform)transform, data.position, data.pressEventCamera, out Vector3 position))
        {
            _image.transform.position = position;
        }
    }

    public void OnEndDrag(PointerEventData data)
    {
        if (!_dragging)
        {
            return;
        }

        var hit = data.pointerCurrentRaycast.gameObject;
        var target = hit == null ? null : hit.GetComponentInParent<StorageDragController>();
        bool accepted = _bar.Drop(_point, _slot, target == null ? DragPoint.Invalid : target._point,
            target == null ? -1 : target._slot);
        ReturnAsync(accepted ? 0 : _bar.Config.DragReturnDuration).Forget();
    }

    private async UniTask ReturnAsync(float duration)
    {
        Vector3 start = _image.transform.position;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            _image.transform.position = Vector3.Lerp(start, _origin, t / duration);
            await UniTask.Yield(destroyCancellationToken);
            if (!_dragging)
            {
                return;
            }
        }

        ResetDrag();
    }

    private void OnDisable() => ResetDrag();

    private void ResetDrag()
    {
        if (!_dragging)
        {
            return;
        }

        _image.transform.position = _origin;
        _image.alpha = 1f;
        _image.blocksRaycasts = true;
        _dragging = false;
        _bar.EndDrag();
    }
}
