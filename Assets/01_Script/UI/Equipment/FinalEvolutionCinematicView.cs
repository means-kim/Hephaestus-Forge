using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 100강 달성 때 초심이 드러나는 7초 연출을 화면 전체에 재생한다. 끝나면 요청한 쪽이 결과 화면을 연다.
public class FinalEvolutionCinematicView : MonoBehaviour
{
    private const float DarkAlpha = 0.85f;
    private const float ShakePixels = 14;
    private const float GrownScale = 2.5f;

    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private RectTransform _shakeRoot;
    [SerializeField] private Image _dark;
    [SerializeField] private Image _light;
    [SerializeField] private Image _sword;
    [SerializeField] private Image _distortion;
    [SerializeField] private Image _whiteFlash;
    [SerializeField] private AudioSource _strikeSound;
    [SerializeField] private Color _platinumColor = new Color32(0xFF, 0xF3, 0xC4, 0xFF);

    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;
    private Sprite _beforeSprite;
    private Sprite _afterSprite;
    private float _originalVolume;

    private bool _playing;
    private int _playCount;

    public void Initialize(PlayEquipmentEffectUseCase playEquipmentEffectUseCase)
    {
        CancelPlayback();
        Unsubscribe();
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _playEquipmentEffectUseCase.Requested += PlayAsync;
    }

    private void OnDisable() => CancelPlayback();

    private void CancelPlayback()
    {
        if (!_playing)
        {
            return;
        }

        _playing = false;
        _playCount++;
        AudioListener.volume = _originalVolume;
        if (_strikeSound != null)
        {
            _strikeSound.Stop();
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEquipmentEffectUseCase != null)
        {
            _playEquipmentEffectUseCase.Requested -= PlayAsync;
        }
    }

    private async UniTask PlayAsync(EquipmentEffect effect)
    {
        if (effect != EquipmentEffect.FinalEvolution)
        {
            return;
        }

        CancelPlayback();
        (string beforeKey, string afterKey) = _playEquipmentEffectUseCase.GetFinalEvolutionAssetKeys();
        _beforeSprite = _catalog.GetSprite(beforeKey);
        _afterSprite = _catalog.GetSprite(afterKey);
        gameObject.SetActive(true);
        if (!isActiveAndEnabled)
        {
            gameObject.SetActive(false);
            throw new System.OperationCanceledException();
        }

        _originalVolume = AudioListener.volume;
        _playing = true;
        int playId = ++_playCount;
        try
        {
            var previous = FinalEvolutionPhase.Gather;
            for (var clock = new EquipmentEffectClock(); clock.Elapsed < FinalEvolutionTimeline.TotalSeconds;
                clock.Advance(Time.unscaledDeltaTime))
            {
                (FinalEvolutionPhase phase, float progress) = FinalEvolutionTimeline.Get(clock.Elapsed);
                if (phase == FinalEvolutionPhase.Strike && previous != phase)
                {
                    _strikeSound.Play();
                }

                previous = phase;
                Pose(phase, progress);
                await UniTask.Yield(destroyCancellationToken);
                if (playId != _playCount)
                {
                    throw new System.OperationCanceledException();
                }
            }
        }
        finally
        {
            // 중단 후 새 연출이 시작됐으면 새 연출의 음량을 유지한다.
            if (playId == _playCount)
            {
                _playing = false;
                AudioListener.volume = _originalVolume;
            }
        }

        gameObject.SetActive(false);
    }

    private void Pose(FinalEvolutionPhase phase, float progress)
    {
        bool isRevealed = phase >= FinalEvolutionPhase.Return;
        // 백색 섬광 뒤에는 모든 소리를 멈추고 초심이 나타날 때 되돌린다.
        AudioListener.volume = phase == FinalEvolutionPhase.Silence ? 0 : _originalVolume;
        SetAlpha(_dark, DarkAlpha * (phase == FinalEvolutionPhase.Gather ? progress : 1));
        _shakeRoot.anchoredPosition = Random.insideUnitCircle * GetShake(phase, progress);

        _sword.sprite = isRevealed ? _afterSprite : _beforeSprite;
        SetAlpha(_sword, GetSwordAlpha(phase, progress));
        _sword.transform.localScale = Vector3.one * (phase == FinalEvolutionPhase.Grow ? Mathf.Lerp(1, GrownScale, progress) : 1);

        SetAlpha(_whiteFlash, GetFlash(phase, progress));
        _light.color = isRevealed ? _platinumColor : Color.white;
        SetAlpha(_light, GetLight(phase, progress));
        SetAlpha(_distortion, phase == FinalEvolutionPhase.Shine ? progress * 0.4f : 0);
        _distortion.transform.localScale = Vector3.one * (1 + (0.08f * Mathf.Sin(progress * Mathf.PI * 4)));
    }

    private static float GetShake(FinalEvolutionPhase phase, float progress)
    {
        return phase switch
        {
            FinalEvolutionPhase.Charge => ShakePixels * progress,
            FinalEvolutionPhase.Strike => ShakePixels * 2 * (1 - progress),
            _ => 0
        };
    }

    private static float GetSwordAlpha(FinalEvolutionPhase phase, float progress)
    {
        return phase switch
        {
            FinalEvolutionPhase.Silence => 0,
            FinalEvolutionPhase.Return => progress,
            _ => 1
        };
    }

    // 거대화 끝에서 화면이 하얗게 되고 정적 동안 걷힌다.
    private static float GetFlash(FinalEvolutionPhase phase, float progress)
    {
        return phase switch
        {
            FinalEvolutionPhase.Grow => progress * progress,
            FinalEvolutionPhase.Silence => 1 - progress,
            _ => 0
        };
    }

    private static float GetLight(FinalEvolutionPhase phase, float progress)
    {
        return phase switch
        {
            FinalEvolutionPhase.Gather => progress * 0.6f,
            FinalEvolutionPhase.Charge => 0.6f + (progress * 0.4f),
            FinalEvolutionPhase.Strike => 1,
            FinalEvolutionPhase.Grow => 1,
            FinalEvolutionPhase.Shine => progress * 0.35f,
            _ => 0
        };
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }
}
