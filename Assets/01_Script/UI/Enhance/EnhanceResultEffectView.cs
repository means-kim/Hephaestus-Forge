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
    private static readonly Vector2 PillarSize = new(110, 460);
    private static readonly Color PillarColor = new Color32(255, 242, 188, 110);

    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private EnhanceInfoView _comboInfo;
    private readonly ForgeArtLayer _backdrop = new();
    private readonly ForgeArtLayer _resultArt = new();
    private readonly ForgeArtLayer _comboArt = new();
    private GameFeelArtCatalog.Entry _resultSheet;
    private GameFeelArtCatalog.Entry _comboSheet;
    private readonly ComboBreakLayer _comboBreak = new();

    [SerializeField] private EnhanceEffectCatalog _catalog;
    [SerializeField] private Image _burst;
    [SerializeField] private TMP_Text _resultText;
    [SerializeField] private Image[] _shards;
    [SerializeField] private Transform _shakeRoot;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioSource _hammerAudio;
    [SerializeField] private BuffDestructionView _destruction;
    [SerializeField] private CanvasGroup _greatBackdrop;
    [SerializeField] private RectTransform _secondRing;
    [SerializeField] private RectTransform _pillar;
    [SerializeField] private RectTransform _shieldLight;
    [SerializeField] private RectTransform[] _relicSlots;

    private EnhanceImpact _impact;
    private RectTransform _sourceSlot;
    private bool _final;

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
    private Vector3 _textScale;
    private Vector3 _shakeOrigin;
    private int _playCount;
    // 구간 진입 강조 중인 타격과 경과 시간. 다음 타격이 와도 끝까지 보여 준다.
    private EnhancePresentationPlan _comboEntry;
    private float _comboElapsed;
    private float _comboSeconds;
    private Sprite _pieceSprite;
    private int _pieceCount;
    private readonly EnhanceSoundPlayback _sounds = new();
    private System.Action _stop;
    private System.Action<AudioClip> _play;

    // 엔딩 회상용. 회차와 첫 타격 여부는 연결부에서 관리한다.
    public event System.Action<AudioClip, float> StrikePlayed;

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        if (_playEnhanceEffectUseCase != null)
        {
            Cancel();
            Unsubscribe();
        }

        ConnectCombo();
        BuildAccents();
        _stop = StopSound;
        _play = PlaySound;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.ResultRequested += Play;
        _playEnhanceEffectUseCase.StrikeRequested += BeginSwing;
        _textOrigin = _resultText.rectTransform.anchoredPosition;
        _textScale = _resultText.rectTransform.localScale;
        _shakeOrigin = _shakeRoot.localPosition;
        Hide();
    }

    private void ConnectCombo()
    {
        if (_comboInfo == null)
        {
            return;
        }

        _comboInfo.SetComboArt(_gameFeelArt);
        _comboInfo.ComboClosed -= HideCombo;
        _comboInfo.ComboClosed += HideCombo;
        _comboInfo.Restored -= Cancel;
        _comboInfo.Restored += Cancel;
        TMP_Text label = _comboInfo.ComboLabel;
        if (label == null)
        {
            return;
        }

        if (_comboAura == null)
        {
            Sprite rays = _gameFeelArt != null ? _gameFeelArt.Find("FX16")?.FrameAt(0) : null;
            if (rays != null)
            {
                _comboAura = EnhanceAccentBuilder.CreateBehind(label.rectTransform, "ComboAura", rays, rays.rect.size);
            }
        }

        if (_comboText == null)
        {
            _comboText = EnhanceAccentBuilder.CloneLabel(label);
        }
    }

    // 씬에 지정한 레이어가 있으면 그대로 쓴다.
    private void BuildAccents()
    {
        if (_pillar == null)
        {
            Image pillar = EnhanceAccentBuilder.CreateBehind(_burst.rectTransform, "GuaranteedPillar", null, PillarSize);
            pillar.color = PillarColor;
            _pillar = pillar.rectTransform;
        }

        Sprite shield = _gameFeelArt != null ? _gameFeelArt.Find("SS09")?.FrameAt(0) : null;
        if (_shieldLight == null && shield != null)
        {
            _shieldLight = EnhanceAccentBuilder.CreateBehind(
                _burst.rectTransform, "ShieldLight", shield, shield.rect.size * 0.5f).rectTransform;
        }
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

        if (_comboInfo != null)
        {
            _comboInfo.ComboClosed -= HideCombo;
            _comboInfo.Restored -= Cancel;
        }
    }

    private void BeginSwing(EnhancePresentationPlan plan)
    {
        if (isActiveAndEnabled)
        {
            _final = plan.Result.IsFinal;
            if (!_sounds.BeginSwing(plan, _catalog, _stop, _play))
            {
                return;
            }
            if (plan.Result.IsDestroyed && _destruction != null)
            {
                _destruction.CaptureBlade();
            }

            if (_final)
            {
                _playCount++;
                Hide();
            }
        }
    }

    private void StopSound()
    {
        if (_audioSource != null)
        {
            _audioSource.Stop();
        }

        if (_hammerAudio != null)
        {
            _hammerAudio.Stop();
            _hammerAudio.pitch = 1;
        }
    }

    private void PlaySound(AudioClip clip)
    {
        bool strike = !_final && clip == _sounds.Strike;
        bool dedicated = strike && _hammerAudio != null;
        AudioSource source = dedicated ? _hammerAudio : _audioSource;
        if (source == null || !source.isActiveAndEnabled)
        {
            return;
        }

        if (dedicated)
        {
            source.pitch = Random.Range(0.97f, 1.03f);
        }

        source.PlayOneShot(clip);
        if (strike)
        {
            StrikePlayed?.Invoke(clip, source.pitch);
        }
    }

    private void Play(EnhancePresentationPlan plan)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (_sounds.Reveal(plan, _catalog, _play) || _sounds.TakeOvertaken(plan))
        {
            // 최종 도전의 반동과 문구는 전용 화면이 맡고 타격음은 그대로 둔다.
            if (!_final)
            {
                var playback = _catalog.Resolve(plan);
                PlayAsync(plan, playback.Effect, playback.Seconds).Forget();
            }
        }
    }

    private async UniTaskVoid PlayAsync(
        EnhancePresentationPlan plan, EnhanceEffectCatalog.EnhanceEffect effect, float seconds)
    {
        // 재생 중에 다음 결과가 나오면 앞의 연출은 멈춘다.
        int playId = ++_playCount;
        float power = 1 + (ComboGain * Mathf.Min(4, plan.ComboEffectTier));
        bool continues = _comboEntry != null && plan.ContinuesEntry(_comboEntry);
        float comboSeconds = plan.EntryTier == ComboTier.Platinum ? 0.7f : seconds;
        float comboStart = continues ? _comboElapsed : 0;
        HideResult();
        if (!continues)
        {
            HideCombo();
            _comboEntry = plan.EntryTier > 0 ? plan : null;
            _comboSeconds = comboSeconds;
        }

        Prepare(plan, effect, power);
        PrepareCombo(plan);
        float playSeconds = Mathf.Max(comboSeconds, _comboSeconds - comboStart);
        for (float elapsed = 0; elapsed < playSeconds; elapsed += Time.unscaledDeltaTime)
        {
            if (elapsed < seconds)
            {
                Pose(effect, power, elapsed / seconds);
                _resultArt.Draw(_burst.rectTransform, _resultSheet, elapsed, _burst.color.a);
            }
            else
            {
                HideResult();
            }

            _comboElapsed = comboStart + elapsed;
            PoseCombo(plan, Mathf.Clamp01(elapsed / comboSeconds));
            PoseEntry(Mathf.Clamp01(_comboElapsed / _comboSeconds));
            _comboArt.Draw(_burst.rectTransform, _comboSheet, _comboElapsed);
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
        _impact = plan.Impact;
        _resultSheet = _gameFeelArt?.Find(ResultArt(_impact));
        if (_impact == EnhanceImpact.GreatSuccess)
        {
            _backdrop.Draw(_burst.rectTransform, _gameFeelArt?.Find("FX19"), 0);
        }
        int slot = plan.Result.Protection?.SlotIndex ?? -1;
        _sourceSlot = slot >= 0 && slot < (_relicSlots?.Length ?? 0) ? _relicSlots[slot] : null;
        _burst.sprite = effect.Sprite;
        _burst.enabled = effect.Sprite != null;
        _resultText.text = EnhanceText.GetResult(plan);
        _resultText.color = Tint();
        int shardCount = Mathf.RoundToInt(effect.ParticleCount * power);
        for (int i = 0; i < _shards.Length; i++)
        {
            _shards[i].gameObject.SetActive(i < shardCount);
            _shards[i].color = Tint();
        }
    }

    // 숫자는 이번 타격, 강조는 구간에 진입한 타격을 따른다.
    private void PrepareCombo(EnhancePresentationPlan plan)
    {
        _comboSheet = _gameFeelArt?.Find(ComboArt(plan.ComboEffectTier));
        if (_comboText != null)
        {
            int count = plan.BreakCombo ? plan.Result.PreviousCombo : plan.Result.NewCombo;
            _comboText.color = EnhanceText.ComboColor(plan.BreakCombo ? plan.PreviousTier : plan.ComboTier);
            _comboText.text = plan.BreakCombo || plan.ComboEffectTier > 0 ? EnhanceText.GetCombo(count) : "";
        }

        _pieceSprite = _gameFeelArt?.Find("FX17")?.FrameAt(0);
        _pieceCount = ComboBreakLayer.GetCount(plan);
        if (_comboAura != null && _comboEntry != null)
        {
            _comboAura.color = EnhanceText.ComboColor(_comboEntry.EntryTier);
        }

        SetAccent(_forgePulse, _comboEntry != null);
        SetAccent(_platinumPulse, _comboEntry?.EntryTier == ComboTier.Platinum);
        SetAccent(_comboFragments, plan.BreakCombo && plan.PreviousTier >= 4);
        SetAccent(_comboSmoke, plan.BreakCombo && plan.PreviousTier >= 5);
        SetAccent(_laurelFade, plan.BreakCombo && plan.PreviousTier == ComboTier.Platinum);
        SetHammer(plan.ComboEffectTier);
    }

    public static string ResultArt(EnhanceImpact impact) => impact switch
    {
        EnhanceImpact.Slip => "FX18",
        EnhanceImpact.GreatSuccess => "SS06",
        EnhanceImpact.GreatFailure => "SS07",
        EnhanceImpact.Protection => "SS09",
        _ => null
    };

    public static string ComboArt(int tier) => tier switch
    {
        ComboTier.Platinum => "SS11",
        5 => "SS12",
        _ => null
    };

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
            _comboBreak.Draw(_comboText.rectTransform, _pieceSprite, _pieceCount, _comboText.color, progress);
        }
    }

    private void PoseEntry(float progress)
    {
        if (progress >= 1)
        {
            _comboEntry = null;
            SetAccent(_forgePulse, false);
            SetAccent(_platinumPulse, false);
        }

        if (_comboAura != null)
        {
            float pulse = Mathf.Sin(progress * Mathf.PI);
            _comboAura.enabled = _comboEntry != null;
            Color color = _comboAura.color;
            color.a = 0.8f * pulse;
            _comboAura.color = color;
            _comboAura.rectTransform.localScale = Vector3.one * (1 + 0.5f * pulse);
        }
    }

    private Color32 Tint()
    {
        return _impact switch
        {
            EnhanceImpact.GreatSuccess => new Color32(255, 213, 74, 255),
            EnhanceImpact.Failure => new Color32(176, 176, 176, 255),
            EnhanceImpact.Slip => new Color32(255, 151, 61, 255),
            EnhanceImpact.GreatFailure => new Color32(255, 82, 82, 255),
            EnhanceImpact.Destruction => new Color32(229, 27, 75, 255),
            EnhanceImpact.Protection => new Color32(98, 207, 255, 255),
            EnhanceImpact.Guaranteed => new Color32(255, 242, 188, 255),
            _ => new Color32(66, 230, 176, 255)
        };
    }

    private void PoseImpact(float p)
    {
        float pulse = Mathf.Sin(Mathf.PI * p);
        Vector2 travel = _impact switch
        {
            EnhanceImpact.Slip => new Vector2(p, -p),
            EnhanceImpact.GreatFailure => Vector2.down * Mathf.Sqrt(p),
            EnhanceImpact.Failure => Vector2.down * (0.2f * p),
            EnhanceImpact.Protection => Vector2.zero,
            _ => Vector2.up * p
        };
        _resultText.rectTransform.anchoredPosition = _textOrigin + travel * TextRise;
        _resultText.rectTransform.localScale = _textScale * (1 + pulse * (_impact == EnhanceImpact.GreatSuccess ? 0.5f : 0.15f));
        PoseLayers(p);
    }

    private void PoseLayers(float p)
    {
        bool great = _impact == EnhanceImpact.GreatSuccess && p < 1;
        if (_greatBackdrop != null)
        {
            _greatBackdrop.alpha = great ? 1 - p : 0;
        }
        if (_secondRing != null)
        {
            _secondRing.gameObject.SetActive(great);
            _secondRing.localScale = Vector3.one * Mathf.Sqrt(p);
        }
        if (_pillar != null)
        {
            _pillar.gameObject.SetActive(_impact == EnhanceImpact.Guaranteed && p < 1);
            _pillar.localScale = new Vector3(1 - p, Mathf.Sqrt(p), 1);
        }
        if (_shieldLight != null)
        {
            bool absorb = _impact == EnhanceImpact.Protection && _sourceSlot != null;
            _shieldLight.gameObject.SetActive(absorb && p < 0.5f);
            if (absorb && p < 0.5f)
            {
                _shieldLight.position = Vector3.Lerp(_sourceSlot.position, _burst.transform.position, p * 2);
            }
        }
    }

    private void Pose(EnhanceEffectCatalog.EnhanceEffect effect, float power, float progress)
    {
        float fade = 1 - (progress * progress);
        Color color = Tint();
        color.a *= fade;
        _burst.color = color;
        _burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(StartScale, effect.Scale * Mathf.Sqrt(power), Mathf.Sqrt(progress));
        _resultText.alpha = fade;
        PoseImpact(progress);
        Vector2 shake = new Vector2(Mathf.Sin(progress * ShakeSpeed), Mathf.Cos(progress * ShakeSpeed * 0.8f));
        _shakeRoot.localPosition = _shakeOrigin + (Vector3)(shake * (effect.Shake * power * (1 - progress)));
        PoseShards(effect, progress);
    }

    // 파편은 위쪽으로 부채꼴로 퍼졌다가 떨어진다.
    private void PoseShards(EnhanceEffectCatalog.EnhanceEffect effect, float progress)
    {
        if (_impact == EnhanceImpact.Protection)
        {
            progress = 1 - progress;
        }
        float distance = _burst.rectTransform.rect.width * effect.Scale;
        for (int i = 0; i < _shards.Length; i++)
        {
            float angle = Mathf.PI * (i + 0.5f) / _shards.Length;
            // 파편마다 거리를 다르게 해 원처럼 보이지 않게 한다.
            float reach = distance * (0.5f + (0.5f * Mathf.Repeat(i * 0.618f, 1)));
            float fall = distance * 0.6f * progress * progress;
            RectTransform shard = _shards[i].rectTransform;
            shard.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (reach * progress) + (Vector2.down * fall);
            if (_impact is EnhanceImpact.Slip or EnhanceImpact.GreatFailure)
            {
                float drift = _impact == EnhanceImpact.Slip ? reach * progress : 0;
                shard.anchoredPosition = new Vector2(drift, -reach * progress);
            }
            shard.localRotation = Quaternion.Euler(0, 0, progress * 720 * (i % 2 == 0 ? 1 : -1));
            shard.localScale = Vector3.one * (1 - (0.7f * progress));
        }
    }

    private void Hide()
    {
        HideCombo();
        HideResult();
    }

    private void HideCombo()
    {
        _comboEntry = null;
        _comboSheet = null;
        _pieceCount = 0;
        _comboBreak.Hide();
        if (_comboText != null)
        {
            _comboText.text = "";
        }

        if (_comboAura != null)
        {
            _comboAura.enabled = false;
        }

        _comboArt.Hide();
        SetHammer(0);
        SetAccent(_forgePulse, false);
        SetAccent(_platinumPulse, false);
        SetAccent(_comboFragments, false);
        SetAccent(_comboSmoke, false);
        SetAccent(_laurelFade, false);
    }

    private void HideResult()
    {
        _backdrop.Hide();
        _resultArt.Hide();
        // 씬 종료 시 외부 장비와 UI가 먼저 파괴될 수 있다. 남아 있는 대상은 각각 복원한다.
        if (_burst != null)
        {
            _burst.enabled = false;
        }
        if (_resultText != null)
        {
            _resultText.text = "";
            _resultText.rectTransform.localScale = _textScale;
        }
        PoseLayers(1);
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
