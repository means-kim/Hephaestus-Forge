using System;
using UnityEngine;

public class RunOpeningView : MonoBehaviour
{
    [SerializeField] private GameObject _blocker;
    [SerializeField] private CanvasGroup _dark;
    [SerializeField] private CanvasGroup _forge;
    [SerializeField] private RectTransform _sword;
    [SerializeField] private GameObject _line;
    [SerializeField] private CanvasGroup[] _panels;
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField] private AudioSource _impact;

    [SerializeField] private RectTransform _frame;

    private IDisposable _input;
    private float[] _panelAlpha;
    private float _forgeAlpha;
    private Vector2 _frameRest;
    private Vector2 _rest;
    [SerializeField] private UnityEngine.UI.Image _iron;
    private Color _ironColor;
    private bool _retry;
    private bool _paused;
    private double _elapsed;
    private float Age => (float)_elapsed;

    public event Action Started;
    public event Action EquipmentRequested;
    public event Action Finished;
    public event Action Cancelled;

    public void Play(RequestStatusManager requests, bool retry)
    {
        if (!isActiveAndEnabled || _input != null)
        {
            return;
        }
        if (_panelAlpha == null || _panelAlpha.Length != _panels.Length)
        {
            _panelAlpha = new float[_panels.Length];
        }
        for (int i = 0; i < _panels.Length; i++)
        {
            _panelAlpha[i] = _panels[i].alpha;
        }
        _forgeAlpha = _forge.alpha;
        if (_frame != null)
        {
            _frameRest = _frame.anchoredPosition;
        }
        _input = requests.LockInput();
        _retry = retry;
        if (_iron != null)
        {
            _ironColor = _iron.color;
        }
        _rest = _sword.anchoredPosition;
        _elapsed = 0;
        var input = _input;
        _blocker.SetActive(true);
        if (_input != input)
        {
            return;
        }
        if (retry && _sparks != null)
        {
            _sparks.Play();
        }
        Draw();
        Started?.Invoke();
        if (retry && _input == input)
        {
            EquipmentRequested?.Invoke();
        }
    }

    private void OnApplicationPause(bool paused) => _paused = paused;

    // 탭 복귀 직후 긴 프레임으로 낙하와 타격을 건너뛰지 않는다.
    public static float FrameSeconds(float delta, bool visible) => visible ? Mathf.Clamp(delta, 0, 0.1f) : 0;

    private void Update()
    {
        if (_input == null)
        {
            return;
        }
        Advance(FrameSeconds(Time.unscaledDeltaTime, Application.isFocused && !_paused));
    }

    private void Advance(float seconds)
    {
        float before = Age;
        _elapsed += seconds;
        if (CrossedImpact(before) && !_retry)
        {
            // 장비 요청 구독자가 회차를 닫거나 교체한 경우 이전 타격을 이어 그리지 않는다.
            var input = _input;
            EquipmentRequested?.Invoke();
            if (_input != input)
            {
                return;
            }
            if (_impact != null)
            {
                _impact.Play();
            }
            if (_sparks != null)
            {
                _sparks.Play();
            }
        }
        Draw();
        if (Age >= Duration(_retry))
        {
            Restore();
            Finished?.Invoke();
        }
    }

    private bool CrossedImpact(float before) => before < 2 && Age >= 2;

    public static float Duration(bool retry) => retry ? 1 : 5;

    public static float Heat(bool retry, float age) =>
        retry ? Mathf.InverseLerp(0, 0.8f, age) : Mathf.InverseLerp(0.5f, 1.5f, age);

    private void Draw()
    {
        float heat = Heat(_retry, Age);
        if (_retry && _iron != null)
        {
            float gray = _ironColor.grayscale;
            _iron.color = Color.Lerp(new Color(gray, gray, gray, _ironColor.a), _ironColor, heat);
        }
        _forge.alpha = _forgeAlpha * heat;
        _dark.alpha = 1 - heat;
        float fall = _retry ? 1 : Mathf.InverseLerp(1.5f, 2, Age);
        float shake = Mathf.InverseLerp(2, 2.5f, Age);
        Vector2 recoil = Vector2.up * (Mathf.Sin(shake * 36) * (1 - shake) * 14);
        _sword.anchoredPosition = _rest + Vector2.up * (900 * (1 - fall * fall));
        if (_frame != null)
        {
            _frame.anchoredPosition = _frameRest + recoil;
        }
        else
        {
            _sword.anchoredPosition += recoil;
        }
        _line.SetActive(!_retry && Age is >= 2.5f and < 4);
        for (int i = 0; i < _panels.Length; i++)
        {
            float start = Duration(_retry) - 1 + 0.6f * i / _panels.Length;
            _panels[i].alpha = _panelAlpha[i] * Mathf.InverseLerp(start, start + 0.4f, Age);
        }
    }

    private void OnDisable() => Cancel();

    public void Cancel()
    {
        if (_input == null)
        {
            return;
        }
        Restore();
        Cancelled?.Invoke();
    }

    private void Restore()
    {
        if (_input == null)
        {
            return;
        }
        var input = _input;
        _input = null;
        input.Dispose();
        if (_impact != null)
        {
            _impact.Stop();
        }
        if (_sword != null)
        {
            _sword.anchoredPosition = _rest;
        }
        if (_frame != null)
        {
            _frame.anchoredPosition = _frameRest;
        }
        if (_retry && _iron != null)
        {
            _iron.color = _ironColor;
        }
        if (_sparks != null)
        {
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (_forge != null)
        {
            _forge.alpha = _forgeAlpha;
        }
        if (_dark != null)
        {
            _dark.alpha = 0;
        }
        if (_line != null)
        {
            _line.SetActive(false);
        }
        for (int i = 0; i < _panels.Length; i++)
        {
            if (_panels[i] != null)
            {
                _panels[i].alpha = _panelAlpha[i];
            }
        }
        if (_blocker != null)
        {
            _blocker.SetActive(false);
        }
    }
}
