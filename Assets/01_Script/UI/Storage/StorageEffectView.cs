using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 응답 반영 후의 슬롯과 활성 장비를 사용한다. 원본 장비의 위치와 배율은 바꾸지 않는다.
public class StorageEffectView : MonoBehaviour
{
    [SerializeField] private RectTransform _anvil;
    [SerializeField] private Image _outgoing;
    [SerializeField] private Image _incoming;
    [SerializeField] private GameObject _openChest;
    [SerializeField] private GameObject _swapArrows;
    [SerializeField] private GameObject _fullWarning;
    private int _generation;
    private StorageSlotView _target;
    private (Vector3 Position, Vector3 Scale) _outOrigin;
    private (Vector3 Position, Vector3 Scale) _inOrigin;

    private void Awake()
    {
        if (_outgoing != null)
        {
            _outOrigin = (_outgoing.transform.localPosition, _outgoing.transform.localScale);
        }
        if (_incoming != null)
        {
            _inOrigin = (_incoming.transform.localPosition, _incoming.transform.localScale);
        }
        Stop();
    }

    public void ShowCapacity(int emptyCount)
    {
        if (_fullWarning != null)
        {
            _fullWarning.SetActive(emptyCount == 0);
        }
    }

    public async UniTask PlayAsync(StorageSlotView slot, Sprite stored, Sprite active, bool swap, float seconds)
    {
        Stop();
        if (!isActiveAndEnabled || _anvil == null || _outgoing == null || stored == null)
        {
            return;
        }
        int generation = _generation;
        _target = slot;
        var start = _anvil.position;
        var end = slot.transform.position;
        try
        {
            slot.SetArriving(true);
            if (_openChest != null)
            {
                _openChest.SetActive(!swap);
            }
            if (_swapArrows != null)
            {
                _swapArrows.SetActive(swap);
            }
            Prepare(_outgoing, stored);
            if (swap && _incoming != null)
            {
                Prepare(_incoming, active);
            }
            double begin = Time.unscaledTimeAsDouble;
            while (generation == _generation && seconds > 0)
            {
                float t = (float)((Time.unscaledTimeAsDouble - begin) / seconds);
                if (t >= 1)
                {
                    break;
                }
                float step = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(swap ? 0 : 0.2f, 1, t));
                if (_outgoing == null)
                {
                    break;
                }
                Pose(_outgoing, start, end, step, _outOrigin.Scale * (1 - 0.5f * step));
                if (swap && _incoming != null)
                {
                    Pose(_incoming, end, start, step, _inOrigin.Scale * (0.5f + 0.5f * step));
                }
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
        }
        finally
        {
            if (this != null && generation == _generation)
            {
                Stop();
            }
        }
    }

    private static void Prepare(Image image, Sprite sprite)
    {
        image.raycastTarget = false;
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    private static void Pose(Image image, Vector3 start, Vector3 end, float step, Vector3 size)
    {
        image.transform.position = Vector3.Lerp(start, end, step);
        image.transform.localScale = size;
    }

    private static void Hide(Image image, (Vector3 Position, Vector3 Scale) origin)
    {
        if (image != null)
        {
            image.enabled = false;
            image.sprite = null;
            image.transform.localScale = origin.Scale;
            image.transform.localPosition = origin.Position;
        }
    }

    public void Stop()
    {
        _generation++;
        if (_target != null)
        {
            _target.SetArriving(false);
            _target = null;
        }
        Hide(_outgoing, _outOrigin);
        Hide(_incoming, _inOrigin);
        if (_openChest != null)
        {
            _openChest.SetActive(false);
        }
        if (_swapArrows != null)
        {
            _swapArrows.SetActive(false);
        }
    }

    private void OnDisable() => Stop();
}
