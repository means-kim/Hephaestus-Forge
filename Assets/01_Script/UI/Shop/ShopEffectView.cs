using System;
using System.Text.Json;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class ShopEffectView : MonoBehaviour
{
    [SerializeField] private AudioClip _shopOpenSound;
    [SerializeField] private AudioClip _buySound;
    [SerializeField] private AudioClip _refreshSound;
    [SerializeField] private AudioClip _lockSound;
    [SerializeField] private AudioClip _unlockSound;
    [SerializeField] private AudioClip _revealSound;
    [SerializeField] private AudioClip _tripleSound;
    private readonly ContentSoundPlayer _sounds = new();

    [SerializeField] private Animator _animator;
    [SerializeField] private ShopFlipView _flip;
    [SerializeField] private Image _goldRing;
    private Vector3 _ringScale;
    private double _ringStart;
    private bool _ringActive;
    private int _refresh;
    private Transform _popup;
    private TMPro.TMP_FontAsset _font;
    private ShopBlessingView _blessing;
    private readonly ShopPurchasePlayback _purchases = new();

    public Func<ShopResponseDto, UniTask> Acquire { get; set; }
    public Func<SynergyChangeDto, UniTask> CompleteSynergy { get; set; }
    public Func<JsonElement, UniTask> CompleteCodex { get; set; }

    private void Awake()
    {
        // 뒤집는 카드 개별 배율은 ShopFlipView가, 전체 카드 묶음은 애니메이터가 복원한다.
        if (_animator != null)
        {
            _animator.writeDefaultValuesOnDisable = true;
        }
        if (_goldRing != null)
        {
            _goldRing.enabled = false;
        }
    }

    internal void BindCards(ShopCardView[] cards, Transform popup, TMPro.TMP_FontAsset font)
    {
        _popup = popup;
        _font = font;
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

    internal void PlayOpen() => _sounds.Play(this, _shopOpenSound);

    internal void PlayLock(bool locked) => _sounds.Play(this, locked ? _lockSound : _unlockSound);

    // 새 전설은 뒤집기 순서의 끝에 모여 있다. 카드 앞면이 보이는 중간 지점을 센다.
    public static int RevealSoundCount(ShopResponseDto result, float progress)
    {
        int total = result.RefreshOrder.Length;
        int count = result.NewLegendaryCount;
        int shown = (int)(Math.Clamp(progress, 0f, 1f) * total + 0.5f);
        int legendary = Math.Clamp(shown - (total - count), 0, count);
        return result.IsTripleLegendary ? Math.Min(legendary, 1) : legendary;
    }

    private void PlayReveals(ShopResponseDto result, float progress, ref int played)
    {
        int shown = RevealSoundCount(result, progress);
        while (played < shown)
        {
            _sounds.Play(this, result.IsTripleLegendary ? _tripleSound : _revealSound);
            played++;
        }
    }

    public async UniTask RefreshAsync(ShopConfigDto config, ShopResponseDto result)
    {
        int version = ++_refresh;
        StopRefresh();
        int played = 0;
        _sounds.Play(this, _refreshSound);
        if (_animator != null)
        {
            _animator.SetTrigger(ShopRefreshSummary.Trigger(result));
        }
        float duration = ShopRefreshSummary.Duration(config, result);
        double start = Time.unscaledTimeAsDouble;
        try
        {
            if (result.IsTripleLegendary && _popup != null)
            {
                if (_blessing == null)
                {
                    _blessing = ShopBlessingView.Create(_popup, _font);
                }
                _blessing.gameObject.SetActive(true);
            }
            if (_flip != null)
            {
                _flip.Begin(result.RefreshOrder, result.FreeRefresh);
            }
            while (version == _refresh && isActiveAndEnabled)
            {
                float elapsed = (float)(Time.unscaledTimeAsDouble - start);
                float progress = duration > 0 ? elapsed / duration : 1;
                PlayReveals(result, progress, ref played);
                if (result.IsTripleLegendary && _blessing != null)
                {
                    _blessing.Draw(progress);
                }
                if (elapsed >= duration)
                {
                    break;
                }
                if (_flip != null)
                {
                    _flip.Draw(progress);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
        }
        finally
        {
            if (this != null && version == _refresh)
            {
                StopRefresh();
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
        _sounds.Play(this, _buySound);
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

    private void StopRefresh()
    {
        if (_blessing != null)
        {
            _blessing.gameObject.SetActive(false);
        }
        if (_flip != null)
        {
            _flip.Stop();
        }
    }

    public void CancelPurchase()
    {
        _sounds.Stop();
        ++_refresh;
        StopRefresh();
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
