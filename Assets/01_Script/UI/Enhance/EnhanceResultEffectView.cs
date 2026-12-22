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

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private Vector2 _textOrigin;
    private Vector3 _shakeOrigin;
    private int _playCount;

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.ResultRequested += Play;
        _textOrigin = _resultText.rectTransform.anchoredPosition;
        _shakeOrigin = _shakeRoot.localPosition;
        Hide();
    }

    private void OnDestroy()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            _playEnhanceEffectUseCase.ResultRequested -= Play;
        }
    }

    private void Play(EnhancePresentationPlan plan)
    {
        PlayAsync(plan, _catalog.Get(plan)).Forget();
    }

    private async UniTaskVoid PlayAsync(EnhancePresentationPlan plan, EnhanceEffectCatalog.EnhanceEffect effect)
    {
        // 재생 중에 다음 결과가 나오면 앞의 연출은 멈춘다.
        int playId = ++_playCount;
        float power = 1 + (ComboGain * plan.ComboTier);
        Prepare(plan, effect, power);
        for (float elapsed = 0; elapsed < effect.Seconds; elapsed += Time.unscaledDeltaTime)
        {
            Pose(effect, power, elapsed / effect.Seconds);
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

        if (effect.Sound != null)
        {
            _audioSource.PlayOneShot(effect.Sound);
        }
    }

    private void Pose(EnhanceEffectCatalog.EnhanceEffect effect, float power, float progress)
    {
        float fade = 1 - (progress * progress);
        Color color = effect.Color;
        color.a *= fade;
        _burst.color = color;
        _burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(StartScale, effect.Scale, Mathf.Sqrt(progress));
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
        _burst.enabled = false;
        _resultText.text = "";
        _shakeRoot.localPosition = _shakeOrigin;
        foreach (Image shard in _shards)
        {
            shard.gameObject.SetActive(false);
        }
    }
}
