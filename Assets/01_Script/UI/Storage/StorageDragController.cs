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

    // 화면 크기가 바뀌면 월드 좌표가 달라지므로 부모 기준 위치를 기억한다.
    private Vector3 _origin;
    private float _originalAlpha;
    private bool _originalRaycasts;
    private bool _dragging;
    private bool _ending;
    private bool _canStart;
    private int _generation;
    private int _pointer;
    private int _pressVersion;

    public void OnInitializePotentialDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        if (_dragging)
        {
            // 응답이나 복귀를 기다리며 누른 슬롯을 잠금 해제 뒤에 놓아도 보관·교체하지 않는다.
            if (_point == DragPoint.StorageSlot)
            {
                data.eligibleForClick = false;
            }
            return;
        }
        data.useDragThreshold = false;
        _pointer = data.pointerId;
        bool available = _bar.CanPress;
        _canStart = available && !_bar.BlocksGameplay;
        _pressVersion = _bar.InputVersion;
        // 활성 장비의 클릭 가능 여부는 축복 건너뛰기도 처리하는 EquipmentClickView가 결정한다.
        if (!available && _point == DragPoint.StorageSlot)
        {
            data.eligibleForClick = false;
        }
    }

    public void OnDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || data.pointerId != _pointer)
        {
            return;
        }
        // 놓은 뒤 다시 눌러 움직여도 응답 대기와 복귀 중인 이미지는 따라가지 않는다.
        if (_ending)
        {
            return;
        }
        if (_point == DragPoint.Anvil || !_bar.Ready)
        {
            return;
        }

        if (!_dragging)
        {
            if (!_canStart || Vector2.Distance(data.position, data.pressPosition) < _bar.Config.DragThresholdPx)
            {
                return;
            }

            // 복원 또는 입력 충돌로 거절된 드래그는 새로 누를 때까지 다시 시도하지 않는다.
            _canStart = false;
            data.eligibleForClick = false;
            if (_pressVersion != _bar.InputVersion || !_bar.BeginDrag(_point, _slot, RestoreImage))
            {
                return;
            }

            _origin = _image.transform.localPosition;
            _originalAlpha = _image.alpha;
            _originalRaycasts = _image.blocksRaycasts;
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
        if (!_dragging || _ending)
        {
            return;
        }
        if (data.button != PointerEventData.InputButton.Left || data.pointerId != _pointer)
        {
            return;
        }
        _ending = true;

        var hit = data.pointerCurrentRaycast.gameObject;
        var target = hit == null ? null : hit.GetComponentInParent<StorageDragController>();
        if (target != null && target._bar != _bar)
        {
            target = null;
        }
        DropAsync(target == null ? DragPoint.Invalid : target._point, target == null ? -1 : target._slot).Forget();
    }

    private async UniTask DropAsync(DragPoint end, int to)
    {
        int generation = _generation;
        bool accepted = false;
        try
        {
            accepted = await _bar.DropAsync(_point, _slot, end, to);
        }
        finally
        {
            if (this != null && generation == _generation && _bar != null)
            {
                await ReturnAsync(accepted ? 0 : _bar.Config.DragReturnDuration);
            }
        }
    }

    private async UniTask ReturnAsync(float duration)
    {
        if (_image == null)
        {
            _bar.EndDrag();
            return;
        }
        Vector3 start = _image.transform.localPosition;
        int generation = _generation;
        for (float t = 0; t < duration && _image != null; t += Time.unscaledDeltaTime)
        {
            _image.transform.localPosition = Vector3.Lerp(start, _origin, t / duration);
            await UniTask.Yield(destroyCancellationToken);
            if (generation != _generation)
            {
                return;
            }
        }

        if (_bar != null)
        {
            _bar.EndDrag();
        }
        else
        {
            RestoreImage();
        }
    }

    private void OnDisable()
    {
        _canStart = false;
        if (_dragging && _bar != null)
        {
            _bar.EndDrag();
        }
        if (_dragging)
        {
            RestoreImage();
        }
    }

    private void RestoreImage()
    {
        _generation++;
        _dragging = false;
        _ending = false;
        if (_image == null)
        {
            return;
        }
        _image.transform.localPosition = _origin;
        _image.alpha = _originalAlpha;
        _image.blocksRaycasts = _originalRaycasts;
    }
}
