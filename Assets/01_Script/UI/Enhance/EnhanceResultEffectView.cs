using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 결과별 충격파, 파편, 장비 흔들림, 글자와 소리를 재생한다. 콤보가 높을수록 강해진다.
public class EnhanceResultEffectView : MonoBehaviour
{
    // 콤보 단계마다 파편과 흔들림을 키우는 비율
    private const float ComboGain = 0.25f;
    private const float StartScale = 0.4f;
    private const float TextRise = 60;
    private const float ShakeSpeed = 90;

    [SerializeField] private EnhanceEffectCatalog _catalog;
    [SerializeField] private Image _burst;
    [SerializeField] private TMP_Text _resultText;
    [SerializeField] private Image[] _shards;
    [SerializeField] private Transform _shakeRoot;
    [SerializeField] private AudioSource _audioSource;

    [SerializeField] private TMP_Text _comboText;
    [SerializeField] private Image _comboAura;
    [SerializeField] private GameObject[] _hammerAccents;
    [SerializeField] private GameObject _forgePulse;
    [SerializeField] private GameObject _platinumPulse;
    [SerializeField] private GameObject _comboFragments;
    [SerializeField] private GameObject _comboSmoke;
    [SerializeField] private GameObject _laurelFade;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private Vector2 _textOrigin;
    private Vector3 _shakeOrigin;
    private int _playCount;
    private readonly EnhanceSoundPlayback _sounds = new();

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        if (_playEnhanceEffectUseCase != null)
        {
            Cancel();
            Unsubscribe();
        }

        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.ResultRequested += Play;
        _playEnhanceEffectUseCase.StrikeRequested += BeginSwing;
        _textOrigin = _resultText.rectTransform.anchoredPosition;
        _shakeOrigin = _shakeRoot.localPosition;
        Hide();
    }

    private void OnDisable()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            Cancel();
        }
    }

    private void Cancel()
    {
        _sounds.Cancel();
        _playCount++;
        StopSound();
        Hide();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            _playEnhanceEffectUseCase.ResultRequested -= Play;
            _playEnhanceEffectUseCase.StrikeRequested -= BeginSwing;
        }
    }

    private void BeginSwing(EnhancePresentationPlan plan)
    {
        if (isActiveAndEnabled)
        {
            _sounds.BeginSwing(plan, _catalog, StopSound, PlaySound);
        }
    }

    private void StopSound()
    {
        if (_audioSource != null)
        {
            _audioSource.Stop();
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(clip);
        }
    }

    private void Play(EnhancePresentationPlan plan)
    {
        if (isActiveAndEnabled && _sounds.Reveal(plan, _catalog, PlaySound))
        {
            // 최종 도전의 반동과 문구는 전용 화면이 맡고 타격음은 그대로 둔다.
            if (!plan.Result.IsFinal)
            {
                PlayAsync(plan, _catalog.Get(plan)).Forget();
            }
        }
    }

    private async UniTaskVoid PlayAsync(EnhancePresentationPlan plan, EnhanceEffectCatalog.EnhanceEffect effect)
    {
        // 재생 중에 다음 결과가 나오면 앞의 연출은 멈춘다.
        int playId = ++_playCount;
        float power = 1 + (ComboGain * Mathf.Min(4, plan.ComboEffectTier));
        float comboSeconds = plan.EntryTier == ComboTier.Platinum ? 0.7f : effect.Seconds;
        Hide();
        Prepare(plan, effect, power);
        for (float elapsed = 0; elapsed < Mathf.Max(effect.Seconds, comboSeconds); elapsed += Time.unscaledDeltaTime)
        {
            if (elapsed < effect.Seconds)
            {
                Pose(effect, power, elapsed / effect.Seconds);
            }
            else
            {
                HideResult();
            }

            PoseCombo(plan, Mathf.Clamp01(elapsed / comboSeconds));
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }

        Hide();
    }

    private void Prepare(EnhancePresentationPlan plan, EnhanceEffectCatalog.EnhanceEffect effect, float power)
    {
        _burst.sprite = effect.Sprite;
        _burst.enabled = true;
        _resultText.text = EnhanceText.GetResult(plan);
        _resultText.color = effect.Color;
        int shardCount = Mathf.RoundToInt(effect.ParticleCount * power);
        for (int i = 0; i < _shards.Length; i++)
        {
            _shards[i].gameObject.SetActive(i < shardCount);
            _shards[i].color = effect.Color;
        }

        if (_comboText != null)
        {
            int combo = plan.BreakCombo ? plan.Result.PreviousCombo : plan.Result.NewCombo;
            _comboText.color = EnhanceText.ComboColor(plan.BreakCombo ? plan.PreviousTier : plan.ComboTier);
            _comboText.text = plan.BreakCombo || plan.ComboEffectTier > 0 ? EnhanceText.GetCombo(combo) : "";
        }

        SetAccent(_forgePulse, plan.EntryTier > 0);
        SetAccent(_platinumPulse, plan.EntryTier == ComboTier.Platinum);
        SetAccent(_comboFragments, plan.BreakCombo && plan.PreviousTier >= 4);
        SetAccent(_comboSmoke, plan.BreakCombo && plan.PreviousTier >= 5);
        SetAccent(_laurelFade, plan.BreakCombo && plan.PreviousTier == ComboTier.Platinum);
        SetHammer(plan.ComboEffectTier);
    }

    private static void SetAccent(GameObject accent, bool active)
    {
        if (accent != null)
        {
            accent.SetActive(active);
        }
    }

    private void SetHammer(int tier)
    {
        for (int i = 0; i < (_hammerAccents?.Length ?? 0); i++)
        {
            SetAccent(_hammerAccents[i], tier == i + 1);
        }
    }

    private void PoseCombo(EnhancePresentationPlan plan, float progress)
    {
        float pulse = Mathf.Sin(progress * Mathf.PI);
        if (_comboText != null)
        {
            _comboText.alpha = 1 - progress * progress;
            _comboText.rectTransform.localScale = Vector3.one * (plan.BreakCombo
                ? 1 - progress : 1 + plan.ComboEffectTier * 0.12f * pulse);
        }

        if (_comboAura != null)
        {
            _comboAura.enabled = plan.EntryTier > 0;
            Color color = _comboAura.color;
            color.a = 0.8f * pulse;
            _comboAura.color = color;
            _comboAura.rectTransform.localScale = Vector3.one * (1 + 0.5f * pulse);
        }
    }

    private void Pose(EnhanceEffectCatalog.EnhanceEffect effect, float power, float progress)
    {
        float fade = 1 - (progress * progress);
        Color color = effect.Color;
        color.a *= fade;
        _burst.color = color;
        _burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(StartScale, effect.Scale * Mathf.Sqrt(power), Mathf.Sqrt(progress));
        _resultText.alpha = fade;
        _resultText.rectTransform.anchoredPosition = _textOrigin + (Vector2.up * (TextRise * progress));
        Vector2 shake = new Vector2(Mathf.Sin(progress * ShakeSpeed), Mathf.Cos(progress * ShakeSpeed * 0.8f));
        _shakeRoot.localPosition = _shakeOrigin + (Vector3)(shake * (effect.Shake * power * (1 - progress)));
        PoseShards(effect, progress);
    }

    // 파편은 위쪽으로 부채꼴로 퍼졌다가 떨어진다.
    private void PoseShards(EnhanceEffectCatalog.EnhanceEffect effect, float progress)
    {
        float distance = _burst.rectTransform.rect.width * effect.Scale;
        for (int i = 0; i < _shards.Length; i++)
        {
            float angle = Mathf.PI * (i + 0.5f) / _shards.Length;
            // 파편마다 거리를 다르게 해 원처럼 보이지 않게 한다.
            float reach = distance * (0.5f + (0.5f * Mathf.Repeat(i * 0.618f, 1)));
            float fall = distance * 0.6f * progress * progress;
            RectTransform shard = _shards[i].rectTransform;
            shard.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (reach * progress) + (Vector2.down * fall);
            shard.localRotation = Quaternion.Euler(0, 0, progress * 720 * (i % 2 == 0 ? 1 : -1));
            shard.localScale = Vector3.one * (1 - (0.7f * progress));
        }
    }

    private void Hide()
    {
        if (_comboText != null)
        {
            _comboText.text = "";
        }

        if (_comboAura != null)
        {
            _comboAura.enabled = false;
        }

        SetHammer(0);
        SetAccent(_forgePulse, false);
        SetAccent(_platinumPulse, false);
        SetAccent(_comboFragments, false);
        SetAccent(_comboSmoke, false);
        SetAccent(_laurelFade, false);
        HideResult();
    }

    private void HideResult()
    {
        // 씬 종료 시 외부 장비와 UI가 먼저 파괴될 수 있다. 남아 있는 대상은 각각 복원한다.
        if (_burst != null)
        {
            _burst.enabled = false;
        }
        if (_resultText != null)
        {
            _resultText.text = "";
        }
        if (_shakeRoot != null)
        {
            _shakeRoot.localPosition = _shakeOrigin;
        }
        foreach (Image shard in _shards ?? System.Array.Empty<Image>())
        {
            if (shard != null)
            {
                shard.gameObject.SetActive(false);
            }
        }
    }
}
