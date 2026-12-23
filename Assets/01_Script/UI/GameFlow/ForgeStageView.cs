using System;
using UnityEngine;
using UnityEngine.UI;

public class ForgeStageView : MonoBehaviour
{
    private const float Contact = 0.14f;
    private const float Hold = 0.045f;
    private const float SwingDuration = 0.43f;
    private const float GrowthDuration = 0.72f;
    private const float ImpactDuration = 0.38f;

    [SerializeField] private Sprite[] _backgrounds;
    [SerializeField] private Image _background;
    [SerializeField] private Image _previous;
    [SerializeField] private RectTransform _hammer;
    [SerializeField] private ForgeLightView _light;
    [SerializeField] private ForgeSparkView _sparks;
    [SerializeField] private CanvasGroup _pattern;
    [SerializeField] private CanvasGroup _silhouettes;

    private RectTransform _frame;
    private Vector2 _origin;
    private Vector3 _scale;
    private Quaternion _rest;
    private float _growth = GrowthDuration;
    private float _swing = SwingDuration;
    private float _impact = ImpactDuration;
    private ForgeLighting _from = ForgeLighting.At(1);
    private ForgeLighting _target = ForgeLighting.At(1);

    private void Awake()
    {
        _frame = (RectTransform)transform;
        _origin = _frame.anchoredPosition;
        _scale = _frame.localScale;
        _rest = _hammer.localRotation;
        ApplyFrame();
    }

    public void ShowStage(int stage, bool animate = false)
    {
        if (stage < 1 || stage > _backgrounds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(stage));
        }

        Sprite next = _backgrounds[stage - 1];
        if (animate && _background.sprite == next)
        {
            return;
        }

        _from = _from.FadeTo(_target, GrowthFade);
        _target = ForgeLighting.At(stage);
        if (!animate || !isActiveAndEnabled)
        {
            _background.sprite = next;
            ResetMotion();
            return;
        }

        // 전환 초반에 다시 성장하면 아직 더 선명한 쪽에서 이어 간다.
        if (_growth >= GrowthDuration * 0.5f)
        {
            _previous.sprite = _background.sprite;
        }
        _background.sprite = next;
        _growth = 0f;
        ApplyFrame();
    }

    public void Strike()
    {
        if (isActiveAndEnabled)
        {
            _swing = 0f;
            _hammer.localRotation = _rest;
        }
    }

    private void Update()
    {
        Advance(Time.deltaTime);
    }

    private void Advance(float delta)
    {
        bool atRest = _swing >= SwingDuration && _impact >= ImpactDuration;
        if (atRest && _growth >= GrowthDuration)
        {
            return;
        }

        _growth = Mathf.Min(GrowthDuration, _growth + delta);
        _impact = Mathf.Min(ImpactDuration, _impact + delta);
        float before = _swing;
        _swing = Mathf.Min(SwingDuration, _swing + delta);
        if (before < Contact && _swing >= Contact)
        {
            _impact = Mathf.Min(ImpactDuration, _swing - Contact);
        }

        // 접촉 순간에는 망치만 잠깐 멈추고 불씨와 반동은 계속 진행한다.
        float down = Mathf.Clamp01(_swing / Contact);
        float up = Mathf.Clamp01((_swing - Contact - Hold) / (SwingDuration - Contact - Hold));
        float angle = -60.5f * down * down * (1f - Mathf.SmoothStep(0f, 1f, up));
        _hammer.localRotation = _rest * Quaternion.Euler(0f, 0f, angle);
        ApplyFrame();
    }

    private float GrowthFade => Mathf.SmoothStep(0f, 1f, _growth / GrowthDuration);

    private void ApplyFrame()
    {
        float fade = GrowthFade;
        ForgeLighting light = _from.FadeTo(_target, fade);
        float value = light.Brightness;
        _background.color = new Color(value, value, value, 1f);
        _previous.enabled = fade < 1f;
        _previous.color = new Color(value, value, value, 1f - fade);
        SetDecoration(_pattern, light.Pattern);
        SetDecoration(_silhouettes, light.Silhouettes);

        float pulse = 4f * fade * (1f - fade);
        float kick = Mathf.Pow(1f - _impact / ImpactDuration, 3f);
        float zoom = pulse * 0.055f + kick * 0.024f;
        Vector2 recoil = new Vector2(Mathf.Sin(_impact * 93f) * 4f, -Mathf.Cos(_impact * 72f) * 8f);
        _frame.localScale = _scale * (1f + zoom);
        _frame.anchoredPosition = _origin + recoil * kick + Vector2.up * (145f * zoom);
        _light.Show(pulse, _impact / ImpactDuration, light.Heat);
        _sparks.Show(_impact / ImpactDuration);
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
        _growth = GrowthDuration;
        _impact = ImpactDuration;
        _swing = SwingDuration;
        _previous.enabled = false;
        if (_frame != null)
        {
            _hammer.localRotation = _rest;
            ApplyFrame();
        }
    }

    private void OnDisable()
    {
        ResetMotion();
    }
}
