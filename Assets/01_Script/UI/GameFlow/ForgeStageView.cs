using System;
using UnityEngine;
using UnityEngine.UI;

public class ForgeStageView : MonoBehaviour
{
    [SerializeField] private Sprite[] _backgrounds;
    [SerializeField] private Image _background;
    [SerializeField] private Image _previous;
    [SerializeField] private RectTransform _hammer;

    private Quaternion _rest;
    private float _fade;
    private float _swing;

    private void Awake()
    {
        _rest = _hammer.localRotation;
    }

    // 이어하기는 즉시 복원하고 성장 연출은 최종 단계만 받는다.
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

        _previous.sprite = _background.sprite;
        _background.sprite = next;
        _fade = animate && isActiveAndEnabled ? 1f : 0f;
        SetOpacity();
    }

    public void Strike()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        _hammer.localRotation = _rest;
        _swing = 1f;
    }

    private void Update()
    {
        if (_fade > 0f)
        {
            _fade = Mathf.Max(0f, _fade - Time.deltaTime / 0.6f);
            SetOpacity();
        }

        if (_swing > 0f)
        {
            _swing = Mathf.Max(0f, _swing - Time.deltaTime / 0.45f);
            float progress = 1f - _swing;
            float angle = progress < 0.4f
                ? Mathf.Pow(progress / 0.4f, 2f)
                : Mathf.SmoothStep(0f, 1f, _swing / 0.6f);
            _hammer.localRotation = _rest * Quaternion.Euler(0f, 0f, -80f * angle);
        }
    }

    private void SetOpacity()
    {
        _previous.enabled = _fade > 0f;
        _previous.color = new Color(1f, 1f, 1f, _fade);
    }

    private void OnDisable()
    {
        _fade = 0f;
        _swing = 0f;
        SetOpacity();
        _hammer.localRotation = _rest;
    }
}
