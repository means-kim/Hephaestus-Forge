using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 응답 반영 후의 슬롯과 활성 장비를 사용한다. 원본 장비의 위치와 배율은 바꾸지 않는다.
public class StorageEffectView : MonoBehaviour
{
    // 입자가 퍼지는 거리(이미지 높이의 배수)
    private const float BurstRadius = 0.7f;

    [SerializeField] private RectTransform _anvil;
    [SerializeField] private Image _outgoing;
    [SerializeField] private Image[] _burst = System.Array.Empty<Image>();
    [SerializeField] private GameObject _openChest;
    [SerializeField] private GameObject _swapArrows;
    [SerializeField] private GameObject _fullWarning;
    private int _generation;
    private StorageSlotView _target;
    private (Vector3 Position, Vector3 Scale) _outOrigin;

    private void Awake()
    {
        if (_outgoing != null)
        {
            _outOrigin = (_outgoing.transform.localPosition, _outgoing.transform.localScale);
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

    public async UniTask PlayAsync(StorageSlotView slot, Sprite stored, bool swap, float seconds, Color grade)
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
            double begin = Time.unscaledTimeAsDouble;
            while (generation == _generation && seconds > 0)
            {
                float time = (float)(Time.unscaledTimeAsDouble - begin);
                if (time >= seconds || _outgoing == null)
                {
                    break;
                }
                float step = StorageMotion.Outgoing(time);
                _outgoing.transform.position = Vector3.Lerp(start, end, step);
                _outgoing.transform.localScale = _outOrigin.Scale * (1 - 0.5f * step);
                if (step >= 1 && _outgoing.enabled)
                {
                    // 도착하면 이동 그림을 실제 슬롯 그림으로 바꾼다.
                    _outgoing.enabled = false;
                    slot.SetArriving(false);
                }
                if (!swap)
                {
                    Burst(_outgoing.transform.position, StorageMotion.Burst(time), grade);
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

    private void Burst(Vector3 center, float step, Color color)
    {
        color.a = 1 - step;
        for (int i = 0; i < _burst.Length; i++)
        {
            if (_burst[i] == null)
            {
                continue;
            }
            _burst[i].enabled = step > 0 && step < 1;
            _burst[i].raycastTarget = false;
            _burst[i].color = color;
            float angle = 2 * Mathf.PI * i / _burst.Length;
            float radius = _outgoing.rectTransform.rect.height * _anvil.lossyScale.y * BurstRadius * step;
            _burst[i].transform.position = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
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
        foreach (var spark in _burst)
        {
            if (spark != null)
            {
                spark.enabled = false;
            }
        }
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
