using System;
using UnityEngine;
using UnityEngine.UI;

public class ForgeStageView : MonoBehaviour
{
    private const float Contact = 0.14f;
    private const float Hold = 0.045f;
    private const float SwingDuration = 0.43f;
    private const float ImpactDuration = 0.38f;
    private const float RiftDuration = 6f / 12f;

    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private Texture2D _furnaceMask;
    [SerializeField] private Texture2D _heatMask;
    [SerializeField] private Shader _heatShader;
    private Material _heat;
    private Material _original;
    private readonly ForgeDecoration _sky = new(4);
    private Sprite[] _skyFrames;
    private float _ambient;
    private readonly GameFeelLayer _lava = new();
    private readonly GameFeelLayer _rift = new();
    private readonly GameFeelLayer _plate = new();

    [SerializeField] private Sprite[] _backgrounds;
    [SerializeField] private Image _background;
    [SerializeField] private Image _previous;
    [SerializeField] private RectTransform _hammer;
    [SerializeField] private ForgeLightView _light;
    [SerializeField] private ForgeSparkView _sparks;
    [SerializeField] private CanvasGroup _pattern;
    [SerializeField] private CanvasGroup _silhouettes;

    [SerializeField] private RectTransform _radialReveal;
    [SerializeField] private Image _revealBackground;
    [SerializeField] private CanvasGroup[] _stageDetails = Array.Empty<CanvasGroup>();
    [SerializeField] private FinalImpactView _finalImpact;
    private int _previousStage;

    private bool _ready;
    private int _stage;
    private Vector3 _revealScale;
    private Quaternion _rest;
    private CanvasGroup _hammerGroup;
    private double _growth;
    private float _lavaTime;
    private float _duration;
    private float _swing = SwingDuration;
    private float _impact = ImpactDuration;
    private ForgeLighting _from = ForgeLighting.At(1);
    private ForgeLighting _target = ForgeLighting.At(1);

    private void Awake()
    {
        _ready = true;
        if (_radialReveal != null)
        {
            _revealScale = _radialReveal.localScale;
        }
        _rest = _hammer.localRotation;
        // 타격 열기 층(MK02)이 망치의 자식이라 그림만 끄지 않고 함께 숨긴다.
        if (!_hammer.TryGetComponent(out _hammerGroup))
        {
            _hammerGroup = _hammer.gameObject.AddComponent<CanvasGroup>();
        }
        DrawHammer();
        ApplyFrame();
    }

    public static float TransitionSeconds(int stage) => stage switch
    {
        2 => 0.4f,
        3 => 0.5f,
        4 => 0.7f,
        5 => 1f,
        6 => 1.5f,
        7 => 2f,
        _ => 0
    };

    public void ShowStage(int stage, bool animate = false)
    {
        if (stage < 1 || stage > _backgrounds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(stage));
        }

        if (animate && stage <= _stage)
        {
            return;
        }
        StopWaiting();
        // 최종 응답 반영은 타격 종료보다 빠르다. BG08로 성공을 예고하지 않는다.
        if (stage == 8 && animate)
        {
            if (_finalImpact != null && _finalImpact.IsStriking)
            {
                _finalImpact.StrikeEnded += RevealFinal;
                return;
            }
        }

        int oldStage = _stage;
        _stage = stage;
        _ambient = 0;
        _sky.Hide();
        _skyFrames = stage switch
        {
            6 => _gameFeelArt?.Find("FX28")?.Frames,
            7 => _gameFeelArt?.Find("FX29")?.Frames,
            _ => null
        };
        DrawBackground();
        _lavaTime = 0;
        Sprite next = _backgrounds[stage - 1];
        float previousFade = GrowthFade;
        _from = _from.FadeTo(_target, previousFade);
        _target = ForgeLighting.At(stage);
        _duration = animate ? TransitionSeconds(stage) : 0;
        if (_duration == 0 || !isActiveAndEnabled)
        {
            _background.sprite = next;
            ResetMotion();
            return;
        }

        // 전환 초반에 다시 성장하면 아직 더 선명한 쪽에서 이어 간다.
        if (previousFade >= 0.5f)
        {
            _previousStage = oldStage;
            _previous.sprite = _background.sprite;
        }
        _background.sprite = next;
        _growth = 0f;
        ApplyFrame();
    }

    private void StopWaiting()
    {
        if (_finalImpact != null)
        {
            _finalImpact.StrikeEnded -= RevealFinal;
        }
    }

    private bool FinalStriking => _finalImpact != null && _finalImpact.IsStriking;

    // 대기 중에는 망치를 숨기고 일반 타격이나 최종 타격이 진행될 때만 보인다.
    public static bool ShowsHammer(float swing, bool finalStriking) => swing < SwingDuration || finalStriking;

    private void DrawHammer()
    {
        if (_hammerGroup != null)
        {
            _hammerGroup.alpha = ShowsHammer(_swing, FinalStriking) ? 1f : 0f;
        }
    }

    // 최종 타격은 LateUpdate에서 끝난다. 다음 Update를 기다리면 대기 자세가 한 프레임 보인다.
    private void HideAfterFinal(bool completed)
    {
        _finalImpact.StrikeEnded -= HideAfterFinal;
        DrawHammer();
    }

    private void RevealFinal(bool completed)
    {
        StopWaiting();
        if (completed)
        {
            ShowStage(8);
        }
    }

    public void Strike()
    {
        // 최종 타격이 같은 프레임에 취소돼도 일반 망치질이 뒤늦게 시작되면 안 된다.
        if (_finalImpact != null && _finalImpact.IsStriking)
        {
            return;
        }
        if (isActiveAndEnabled)
        {
            _swing = 0f;
            _hammer.localRotation = _rest;
            DrawHammer();
        }
    }

    public void CancelStrike()
    {
        if (_swing >= SwingDuration && _impact >= ImpactDuration)
        {
            return;
        }
        // 성장 전환과 최종 타격의 공유 망치 자세는 건드리지 않는다.
        _swing = SwingDuration;
        _impact = ImpactDuration;
        if (_finalImpact == null || !_finalImpact.IsStriking)
        {
            _hammer.localRotation = _rest;
        }
        DrawHammer();
        DrawImpact(_from.FadeTo(_target, GrowthFade).Heat);
    }

    private void Update()
    {
        if (Application.isFocused)
        {
            Advance(Mathf.Min(Time.deltaTime, 0.1f));
        }
    }

    private void Advance(float delta)
    {
        // 일반 타격의 시간만 정리한다. 공유 망치의 자세와 복원은 FinalImpactView가 맡는다.
        if (_finalImpact != null && _finalImpact.IsStriking)
        {
            _swing = SwingDuration;
            _impact = ImpactDuration;
            _finalImpact.StrikeEnded -= HideAfterFinal;
            _finalImpact.StrikeEnded += HideAfterFinal;
            DrawHammer();
            ApplyFrame();
            return;
        }
        if (_stage is 5 or 7)
        {
            _ambient = (_ambient + delta) % (2 * Mathf.PI);
            DrawBackground();
        }
        if (_stage == 5)
        {
            _lavaTime = (_lavaTime + delta) % 0.6f;
            DrawLava();
        }
        bool atRest = _swing >= SwingDuration && _impact >= ImpactDuration;
        if (atRest && (float)_growth >= _duration)
        {
            return;
        }

        _growth = Math.Min(_duration, _growth + delta);
        _impact = Mathf.Min(ImpactDuration, _impact + delta);
        float before = _swing;
        _swing = Mathf.Min(SwingDuration, _swing + delta);
        if (before < Contact && _swing >= Contact)
        {
            _impact = Mathf.Min(ImpactDuration, _swing - Contact);
        }

        // 접촉 순간에는 망치만 잠깐 멈춘다. 화면 반동과 확대는 공통 재생기가 맡는다.
        float down = Mathf.Clamp01(_swing / Contact);
        float up = Mathf.Clamp01((_swing - Contact - Hold) / (SwingDuration - Contact - Hold));
        float angle = -60.5f * down * down * (1f - Mathf.SmoothStep(0f, 1f, up));
        _hammer.localRotation = _rest * Quaternion.Euler(0f, 0f, angle);
        DrawHammer();
        ApplyFrame();
    }

    private float GrowthFade => _duration == 0 ? 1 : Mathf.SmoothStep(0f, 1f, (float)_growth / _duration);

    private void OnEnable()
    {
        if (_stage > 0)
        {
            DrawBackground();
        }
    }

    private void DrawBackground()
    {
        if (_stage != 5)
        {
            RestoreMaterial();
            _sky.DrawSky(_background.transform, _stage, _skyFrames, _ambient);
            return;
        }
        if (_furnaceMask == null || _heatMask == null
            || !GameFeelShader.Supports(_heatShader, "_FurnaceMask", "_HeatMask"))
        {
            RestoreMaterial();
            return;
        }
        if (_heat == null)
        {
            _heat = new Material(_heatShader) { hideFlags = HideFlags.HideAndDontSave };
            _heat.SetTexture("_FurnaceMask", _furnaceMask);
            _heat.SetTexture("_HeatMask", _heatMask);
        }
        if (_background.material != _heat)
        {
            _original = _background.material;
            _background.material = _heat;
        }
        _heat.SetFloat("_Phase", _ambient);
    }

    private void RestoreMaterial()
    {
        if (_heat == null || _background == null)
        {
            return;
        }
        if (_background.material == _heat)
        {
            _background.material = _original;
        }
    }

    private void OnDestroy()
    {
        if (_heat == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(_heat);
        }
        else
        {
            DestroyImmediate(_heat);
        }
    }

    private void DrawLava()
    {
        _lava.Show(_gameFeelArt, "SS18", _background.transform,
            _stage == 5 ? _lavaTime : -1, new Vector2(0.132f, 0.38f), new Vector2(0.085f, 0.13f));
    }

    private void ApplyFrame()
    {
        float fade = GrowthFade;
        DrawLava();
        float age = (float)_growth < _duration ? (float)_growth : -1;
        // 이전 배경이 균열을 덮지 않도록 BG07 전환의 마지막 여섯 프레임에 맞춘다.
        float riftAge = _stage == 7 && age >= 0 ? age - (_duration - RiftDuration) : -1;
        _rift.Show(_gameFeelArt, "SS19", _background.transform, riftAge,
            new Vector2(0.7f, 0.65f), new Vector2(0.4f, 0.7f));
        _plate.Show(_gameFeelArt, "UI32", transform, age, new Vector2(0.5f, 0.8f),
            new Vector2(0.45f, 0.2f), Mathf.Sin(fade * Mathf.PI));
        ForgeLighting light = _from.FadeTo(_target, fade);
        float value = light.Brightness;
        _background.color = new Color(value, value, value, 1f);
        _previous.enabled = (float)_growth < _duration;
        _previous.color = new Color(value, value, value, 1f - fade);
        SetDecoration(_pattern, light.Pattern);
        SetDecoration(_silhouettes, light.Silhouettes);

        if (_radialReveal != null)
        {
            _radialReveal.localScale = _revealScale * fade;
            _radialReveal.gameObject.SetActive(_previous.enabled);
            if (_revealBackground != null)
            {
                _revealBackground.sprite = _background.sprite;
                _revealBackground.color = _background.color;
                // 원형 마스크 안의 배경은 확대되지 않게 한다.
                _revealBackground.rectTransform.localScale = Vector3.one / Mathf.Max(fade, 0.001f);
            }
        }
        for (int i = 0; i < _stageDetails.Length; i++)
        {
            float alpha = i + 1 == _previousStage ? 1 - fade : 0;
            SetDecoration(_stageDetails[i], i + 1 == _stage ? fade : alpha);
        }
        DrawImpact(light.Heat);
    }

    private void DrawImpact(float heat)
    {
        if (_light != null)
        {
            _light.Show(0, _impact / ImpactDuration, heat);
        }
        if (_sparks != null)
        {
            _sparks.Show(_impact / ImpactDuration);
        }
    }

    private static void SetDecoration(CanvasGroup group, float alpha)
    {
        if (group != null)
        {
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = alpha;
        }
    }

    private void ResetMotion()
    {
        _growth = _duration;
        _impact = ImpactDuration;
        _swing = SwingDuration;
        if (_previous != null)
        {
            _previous.enabled = false;
        }
        if (_ready && _hammer != null)
        {
            _hammer.localRotation = _rest;
            DrawHammer();
        }
        if (_ready && _background != null)
        {
            if (_previous != null)
            {
                ApplyFrame();
            }
        }
    }

    private void OnDisable()
    {
        StopWaiting();
        if (_finalImpact != null)
        {
            _finalImpact.StrikeEnded -= HideAfterFinal;
        }
        _sky.Hide();
        RestoreMaterial();
        ResetMotion();
        if (_hammerGroup != null)
        {
            _hammerGroup.alpha = 0f;
        }
    }
}
