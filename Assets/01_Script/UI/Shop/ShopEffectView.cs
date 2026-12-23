using System;
using System.Text.Json;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class ShopEffectView : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private ShopFlipView _flip;
    [SerializeField] private Image _goldRing;
    private Vector3 _ringScale;
    private double _ringStart;
    private bool _ringActive;
    private int _refresh;
    private readonly ShopPurchasePlayback _purchases = new();

    public Func<ShopResponseDto, UniTask> Acquire { get; set; }
    public Func<SynergyChangeDto, UniTask> CompleteSynergy { get; set; }
    public Func<JsonElement, UniTask> CompleteCodex { get; set; }

    private void Awake()
    {
        if (_goldRing != null)
        {
            _goldRing.enabled = false;
        }
    }

    internal void BindCards(ShopCardView[] cards)
    {
        if (_flip != null)
        {
            return;
        }
        var backs = Array.ConvertAll(cards, card => card.PrepareBack());
        if (Array.Exists(backs, back => back != null))
        {
            _flip = gameObject.AddComponent<ShopFlipView>();
            _flip.Bind(Array.ConvertAll(cards, card => (RectTransform)card.transform), backs);
        }
    }

    public async UniTask RefreshAsync(ShopConfigDto config, ShopResponseDto result)
    {
        int version = ++_refresh;
        if (_animator != null)
        {
            _animator.SetTrigger(ShopRefreshSummary.Trigger(result));
        }
        float duration = ShopRefreshSummary.Duration(config, result);
        double start = Time.unscaledTimeAsDouble;
        try
        {
            if (_flip != null)
            {
                _flip.Begin(result.RefreshOrder, result.FreeRefresh);
            }
            while (version == _refresh && isActiveAndEnabled)
            {
                float elapsed = (float)(Time.unscaledTimeAsDouble - start);
                if (elapsed >= duration)
                {
                    break;
                }
                if (_flip != null)
                {
                    _flip.Draw(elapsed / duration);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
        }
        finally
        {
            if (this != null && version == _refresh && _flip != null)
            {
                _flip.Stop();
            }
        }
    }

    public UniTask PurchaseAsync(ShopResponseDto result, bool legendary)
    {
        StopRing();
        return _purchases.PlayAsync(result, item => StartAcquisition(item, legendary), CompleteSynergy, CompleteCodex, destroyCancellationToken);
    }

    private UniTask StartAcquisition(ShopResponseDto result, bool legendary)
    {
        if (_animator != null)
        {
            _animator.SetTrigger("Purchased");
        }
        // 배경과 슬롯 이동은 유물 획득 콜백 소유다. 같은 시간 안에서 원만 펼친다.
        if (legendary && _goldRing != null && _goldRing.sprite != null)
        {
            _ringScale = _goldRing.transform.localScale;
            _ringStart = Time.unscaledTimeAsDouble;
            _ringActive = true;
            _goldRing.raycastTarget = false;
            _goldRing.enabled = true;
            _goldRing.transform.localScale = Vector3.zero;
        }
        return Acquire?.Invoke(result) ?? UniTask.CompletedTask;
    }

    private void Update()
    {
        if (!_ringActive)
        {
            return;
        }
        float t = (float)((Time.unscaledTimeAsDouble - _ringStart) / 0.6);
        if (t >= 1 || _goldRing == null)
        {
            StopRing();
            return;
        }
        _goldRing.transform.localScale = _ringScale * Mathf.SmoothStep(0, 1, t);
    }

    private void StopRing()
    {
        if (_ringActive && _goldRing != null)
        {
            _goldRing.enabled = false;
            _goldRing.transform.localScale = _ringScale;
        }
        _ringActive = false;
    }

    public void CancelPurchase()
    {
        ++_refresh;
        if (_flip != null)
        {
            _flip.Stop();
        }
        StopRing();
        _purchases.Cancel();
    }

    private void OnDisable() => CancelPurchase();

    public static async UniTask PlayPurchaseAsync(ShopResponseDto result, Func<ShopResponseDto, UniTask> acquire,
        Func<SynergyChangeDto, UniTask> synergy, Func<JsonElement, UniTask> codex, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (acquire != null)
        {
            await acquire(result);
        }

        token.ThrowIfCancellationRequested();
        if (synergy != null && result.Synergy?.Activated?.Length > 0)
        {
            await synergy(result.Synergy);
        }

        token.ThrowIfCancellationRequested();
        if (codex != null && result.CodexEvents.ValueKind == JsonValueKind.Array)
        {
            if (result.CodexEvents.GetArrayLength() > 0)
            {
                await codex(result.CodexEvents);
            }
        }
    }
}
