using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 팔린 장비 자리에서 금화가 골드 표시로 날아가는 연출을 재생한다.
public class SellEffectView : MonoBehaviour
{
    // 원문 §12.3의 금화 이동 구간(전체 0.2초 중 0.03~0.18초)
    private const float MoveStart = 0.15f;
    private const float MoveEnd = 0.9f;
    // 금화마다 출발을 조금씩 늦추는 비율과 처음 퍼지는 거리
    private const float Stagger = 0.4f;
    private const float Spread = 90f;

    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private SaleParticleTiers _tiers = new();
    [SerializeField] private RectTransform[] _coins;
    private Image[] _coinImages;
    private Color[] _coinColors;
    [SerializeField] private Transform _equipment;
    [SerializeField] private RectTransform _goldIcon;
    [SerializeField] private AudioSource _sound;
    [SerializeField] private RectTransform[] _ether;
    [SerializeField] private RectTransform[] _storageHighlights;
    [SerializeField] private RectTransform _soldSilhouette;

    private SaleSummary _last;
    private Vector3? _silhouetteScale;

    private PlaySaleEffectUseCase _playSaleEffectUseCase;

    private int _playCount;

    public void Initialize(PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        if (_playSaleEffectUseCase != null)
        {
            StopPlayback();
            Unsubscribe();
        }

        FillPool(ref _coins, _tiers.Coins(long.MaxValue));
        FillPool(ref _ether, _tiers.Gems(long.MaxValue));
        if (_gameFeelArt != null && _coins != null)
        {
            _coinImages = new Image[_coins.Length];
            _coinColors = new Color[_coins.Length];
            for (int i = 0; i < _coins.Length; i++)
            {
                if (_coins[i] != null && _coins[i].TryGetComponent(out Image image))
                {
                    _coinImages[i] = image;
                    _coinColors[i] = image.color;
                }
            }
        }

        _playSaleEffectUseCase = playSaleEffectUseCase;
        _playSaleEffectUseCase.Requested += PlayAsync;
        Clear();
    }

    // 씬에 놓인 입자가 가장 큰 상한보다 적으면 첫 입자를 복제해 채운다. 다시 연결해도 늘어나지 않는다.
    private static void FillPool(ref RectTransform[] pool, int size)
    {
        int count = pool?.Length ?? 0;
        RectTransform source = count == 0 ? null : pool[0];
        if (source == null || count >= size)
        {
            return;
        }

        System.Array.Resize(ref pool, size);
        for (int i = count; i < size; i++)
        {
            pool[i] = Instantiate(source, source.parent);
        }
    }

    private void OnDisable()
    {
        if (_playSaleEffectUseCase != null)
        {
            StopPlayback();
        }
    }

    private void StopPlayback()
    {
        _playCount++;
        if (_sound != null)
        {
            _sound.Stop();
        }
        Clear();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playSaleEffectUseCase != null)
        {
            _playSaleEffectUseCase.Requested -= PlayAsync;
        }
    }

    private async UniTask PlayAsync(SaleSummary summary)
    {
        if (!isActiveAndEnabled || _last == summary)
        {
            return;
        }

        _last = summary;
        StopPlayback();
        int playId = _playCount;
        (int Coins, int Gems) limits = (_tiers.Coins(summary.Gold), _tiers.Gems(summary.Ether));
        // 보관 장비는 실수령이 없어도 판매된 칸을 거래당 한 번의 연출로 표시한다.
        bool hasReward = limits != (0, 0);
        bool shrink = summary.IsFreeReplacement && _soldSilhouette != null;
        bool showSlots = summary.IsStorage || shrink;
        if (!hasReward && !showSlots)
        {
            return;
        }

        float seconds = _playSaleEffectUseCase.Duration;
        Vector3 origin = Vector3.zero;
        if (!summary.IsStorage && _equipment != null)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            origin = camera.WorldToScreenPoint(_equipment.position);
        }
        if (hasReward && _sound != null)
        {
            _sound.Play();
        }
        int count = summary.IsStorage ? summary.SoldSlots.Length : 1;
        if (shrink)
        {
            _silhouetteScale = _soldSilhouette.localScale;
        }
        var spin = _gameFeelArt?.Find("SS16");
        int shown = -1;
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            float progress = elapsed / seconds;
            int index = Mathf.FloorToInt(progress * count);
            // 프레임이 느려도 건너뛴 슬롯을 다른 장비로 대체하지 않는다.
            while (showSlots && shown < index && shown + 1 < count)
            {
                shown++;
                RectTransform highlight = summary.IsStorage ? Slot(summary.SoldSlots[shown]) : _soldSilhouette;
                if (highlight != null)
                {
                    highlight.gameObject.SetActive(true);
                    if (!summary.IsStorage)
                    {
                        highlight.position = origin;
                    }
                }
            }

            if (shrink && _soldSilhouette != null)
            {
                // 장비 착지(전체 60%) 전에 사라지고 같은 0.2초 안에 끝낸다.
                _soldSilhouette.localScale = _silhouetteScale.Value * (1 - Mathf.Clamp01(progress / 0.6f));
            }
            float move = Mathf.InverseLerp(MoveStart, MoveEnd, progress);
            if (spin != null)
            {
                DrawCoins(spin.FrameAt(elapsed), limits.Coins);
            }
            Pose(_coins, limits.Coins, summary, origin, move, false);
            Pose(_ether, limits.Gems, summary, origin, move, true);
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }

        Clear();
    }

    private RectTransform Slot(int index)
    {
        return index >= 0 && index < (_storageHighlights?.Length ?? 0) ? _storageHighlights[index] : null;
    }

    private void Pose(RectTransform[] pool, int limit, SaleSummary summary, Vector3 origin, float p, bool ether)
    {
        if (!ether && _goldIcon == null)
        {
            Hide(pool);
            return;
        }

        int count = Mathf.Min(limit, pool?.Length ?? 0);
        for (int i = 0; i < count; i++)
        {
            RectTransform particle = pool[i];
            if (particle == null)
            {
                continue;
            }

            float delay = Stagger * i / count;
            if (summary.IsStorage)
            {
                int index = summary.RewardIndex(i, ether);
                if (index < 0)
                {
                    Hide(pool);
                    return;
                }
                RectTransform slot = Slot(summary.SoldSlots[index]);
                if (slot == null || !slot.gameObject.activeInHierarchy)
                {
                    particle.gameObject.SetActive(false);
                    continue;
                }
                origin = slot.position;
                delay = (float)index / summary.SoldSlots.Length;
            }
            if (p < delay)
            {
                continue;
            }

            float t = Mathf.Clamp01((p - delay) / (1 - delay));
            float angle = 2 * Mathf.PI * i / count;
            Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            float distance = Spread * transform.lossyScale.x;
            particle.gameObject.SetActive(t < 1);
            if (ether)
            {
                particle.position = origin + (Vector3.up * t + direction * (0.2f * t)) * distance;
                continue;
            }

            Vector3 scatter = origin + direction * (distance * Mathf.Sin(t * Mathf.PI));
            particle.position = Vector3.Lerp(scatter, _goldIcon.position, t * t);
        }
    }

    private void DrawCoins(Sprite frame, int limit)
    {
        int count = Mathf.Min(limit, _coinImages?.Length ?? 0);
        for (int i = 0; i < count; i++)
        {
            if (_coinImages[i] != null)
            {
                _coinImages[i].overrideSprite = frame;
                _coinImages[i].color = frame != null ? Color.white : _coinColors[i];
            }
        }
    }

    private void Clear()
    {
        DrawCoins(null, _coinImages?.Length ?? 0);
        Hide(_coins);
        Hide(_ether);
        Hide(_storageHighlights);
        if (_soldSilhouette != null)
        {
            _soldSilhouette.gameObject.SetActive(false);
            if (_silhouetteScale.HasValue)
            {
                _soldSilhouette.localScale = _silhouetteScale.Value;
            }
        }
        _silhouetteScale = null;
    }

    private static void Hide(RectTransform[] pool)
    {
        foreach (RectTransform item in pool ?? System.Array.Empty<RectTransform>())
        {
            if (item != null)
            {
                item.gameObject.SetActive(false);
            }
        }
    }
}
